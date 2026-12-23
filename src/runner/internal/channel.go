package internal

import (
	"context"
	"errors"
	"fmt"
	"net/http"
	"net/url"
	"reconmap/runner/internal/protocol"
	"strings"
	"sync"
	"sync/atomic"
	"time"

	"github.com/gorilla/websocket"
	"google.golang.org/protobuf/proto"
)

const (
	channelPath = "/runners/channel"

	channelRequestTimeout = 30 * time.Second
	// channelPingInterval is shorter than the 60 seconds after which proxies usually drop an idle connection.
	channelPingInterval = 30 * time.Second

	channelMinReconnectDelay = time.Second
	channelMaxReconnectDelay = 30 * time.Second
	// A connection that lasted this long was healthy, so the next one is attempted without a long delay.
	channelHealthyAfter = channelMaxReconnectDelay

	// maxJobErrorBytes keeps job results well under the message size the API accepts.
	maxJobErrorBytes = 64 * 1024
)

var (
	// ErrJobLost means the job no longer belongs to this runner, which must stop working on it.
	ErrJobLost = errors.New("the job no longer belongs to this runner")

	errChannelClosed = errors.New("not connected to the API")
)

// serverChannel is the runner's WebSocket connection to the API, which it reopens whenever it closes.
// Requests fail with errChannelClosed while it is disconnected; callers retry them.
type serverChannel struct {
	accessToken func() (string, error)
	// jobAvailable receives a value when there may be jobs to claim: the API queued one, or the
	// runner has just connected.
	jobAvailable chan struct{}

	session atomic.Pointer[channelSession]
	// booted is only used by the keepAlive goroutine, of which there is one at a time.
	booted bool
}

func newServerChannel(accessToken func() (string, error)) *serverChannel {
	return &serverChannel{accessToken: accessToken, jobAvailable: make(chan struct{}, 1)}
}

// channelURL returns the WebSocket URL of the channel for a REST API base URI such as http://host/api.
func channelURL(apiBaseUri string) (string, error) {
	parsed, err := url.Parse(apiBaseUri)
	if err != nil {
		return "", fmt.Errorf("parse the API base URI: %w", err)
	}
	switch parsed.Scheme {
	case "http":
		parsed.Scheme = "ws"
	case "https":
		parsed.Scheme = "wss"
	default:
		return "", fmt.Errorf("the API base URI must start with http:// or https://: %q", apiBaseUri)
	}
	return parsed.JoinPath(channelPath).String(), nil
}

// run keeps the channel connected until ctx is done.
func (c *serverChannel) run(ctx context.Context, url string, boot *protocol.Boot) {
	delay := channelMinReconnectDelay
	for {
		connectedAt := time.Now()
		conn, err := c.connect(ctx, url)
		if err == nil {
			logger.Info("connected to the API")
			err = c.serve(ctx, conn, boot)
			if time.Since(connectedAt) >= channelHealthyAfter {
				delay = channelMinReconnectDelay
			}
		}
		if ctx.Err() != nil {
			return
		}
		if websocket.IsCloseError(err, websocket.CloseNormalClosure, websocket.CloseGoingAway) {
			logger.Infof("the API closed the connection, reconnecting in %s: %v", delay, err)
		} else {
			logger.Errorf("not connected to the API, retrying in %s: %v", delay, err)
		}

		select {
		case <-ctx.Done():
			return
		case <-time.After(delay):
		}
		delay = min(2*delay, channelMaxReconnectDelay)
	}
}

func (c *serverChannel) connect(ctx context.Context, url string) (*websocket.Conn, error) {
	accessToken, err := c.accessToken()
	if err != nil {
		return nil, err
	}

	ctx, cancel := context.WithTimeout(ctx, channelRequestTimeout)
	defer cancel()
	header := http.Header{"Authorization": {"Bearer " + accessToken}}
	conn, response, err := websocket.DefaultDialer.DialContext(ctx, url, header)
	if err != nil {
		if response != nil {
			return nil, fmt.Errorf("%w: %s", err, response.Status)
		}
		return nil, err
	}
	return conn, nil
}

// serve uses a connection until it closes, and returns the reason.
func (c *serverChannel) serve(ctx context.Context, conn *websocket.Conn, boot *protocol.Boot) error {
	session := newChannelSession(conn)
	stopOnDone := context.AfterFunc(ctx, func() {
		message := websocket.FormatCloseMessage(websocket.CloseNormalClosure, "runner stopped")
		_ = conn.WriteControl(websocket.CloseMessage, message, time.Now().Add(time.Second))
		_ = conn.Close()
	})
	defer stopOnDone()

	c.session.Store(session)
	var background sync.WaitGroup
	background.Go(func() { c.keepAlive(session, boot) })

	err := session.receive(c.signalJobAvailable)

	c.session.Store(nil)
	_ = conn.Close()
	close(session.closed)
	background.Wait()
	return err
}

// keepAlive announces the runner, once per process, and then pings the API until the session closes.
func (c *serverChannel) keepAlive(session *channelSession, boot *protocol.Boot) {
	ticker := time.NewTicker(channelPingInterval)
	defer ticker.Stop()

	c.signalJobAvailable()
	for {
		message := &protocol.RunnerMessage{Payload: &protocol.RunnerMessage_Ping{Ping: &protocol.Ping{}}}
		if !c.booted {
			message.Payload = &protocol.RunnerMessage_Boot{Boot: boot}
		}
		if _, err := session.request(message); err == nil {
			c.booted = true
		} else if !errors.Is(err, errChannelClosed) {
			logger.Errorf("unable to notify the API that the runner is up: %v", err)
		}

		select {
		case <-session.closed:
			return
		case <-ticker.C:
		}
	}
}

func (c *serverChannel) signalJobAvailable() {
	select {
	case c.jobAvailable <- struct{}{}:
	default: // A signal is already waiting.
	}
}

func (c *serverChannel) request(message *protocol.RunnerMessage) (*protocol.ServerMessage, error) {
	session := c.session.Load()
	if session == nil {
		return nil, errChannelClosed
	}
	return session.request(message)
}

// claimJob leases the next queued job to this runner. It returns nil when nothing is queued.
func (c *serverChannel) claimJob() (*protocol.Job, error) {
	reply, err := c.request(&protocol.RunnerMessage{
		Payload: &protocol.RunnerMessage_ClaimJob{ClaimJob: &protocol.ClaimJob{}},
	})
	if err != nil {
		return nil, err
	}
	return reply.GetJob(), nil
}

// renewJobLease keeps a running job assigned to this runner. It returns ErrJobLost if it no longer is.
func (c *serverChannel) renewJobLease(jobId int32) error {
	_, err := c.request(&protocol.RunnerMessage{
		Payload: &protocol.RunnerMessage_RenewLease{RenewLease: &protocol.RenewLease{JobId: jobId}},
	})
	return err
}

// reportJobResult tells the API how a job ended. It returns ErrJobLost if the job is not this runner's.
func (c *serverChannel) reportJobResult(result *protocol.JobResult) error {
	_, err := c.request(&protocol.RunnerMessage{Payload: &protocol.RunnerMessage_JobResult{JobResult: result}})
	return err
}

// jobErrorText returns the text of err in a form that fits in a message: errors can quote the output of
// a command, which may be long or not text, and protobuf strings must be valid UTF-8.
func jobErrorText(err error) string {
	text := err.Error()
	if len(text) > maxJobErrorBytes {
		text = text[:maxJobErrorBytes]
	}
	return strings.ReplaceAll(strings.ToValidUTF8(text, "\uFFFD"), "\x00", "")
}

// channelSession is one connection to the API. It matches replies to the requests that wait for them.
type channelSession struct {
	conn    *websocket.Conn
	writeMu sync.Mutex
	// closed is closed after the last reply was delivered.
	closed chan struct{}

	mu      sync.Mutex
	lastID  uint64
	pending map[uint64]chan *protocol.ServerMessage
}

func newChannelSession(conn *websocket.Conn) *channelSession {
	return &channelSession{
		conn:    conn,
		closed:  make(chan struct{}),
		pending: map[uint64]chan *protocol.ServerMessage{},
	}
}

// receive delivers the API's messages until the connection closes, and returns the reason.
func (s *channelSession) receive(onJobAvailable func()) error {
	for {
		messageType, data, err := s.conn.ReadMessage()
		if err != nil {
			return err
		}
		message := &protocol.ServerMessage{}
		if messageType != websocket.BinaryMessage {
			return errors.New("unexpected text message from the API")
		}
		if err := proto.Unmarshal(data, message); err != nil {
			return fmt.Errorf("decode a message from the API: %w", err)
		}

		if message.GetJobAvailable() != nil {
			onJobAvailable()
			continue
		}
		s.mu.Lock()
		reply := s.pending[message.GetRequestId()]
		delete(s.pending, message.GetRequestId())
		s.mu.Unlock()
		if reply != nil {
			reply <- message
		}
	}
}

// request sends a message and waits for its reply. A request that times out closes the connection,
// because that is how a dead one is noticed.
func (s *channelSession) request(message *protocol.RunnerMessage) (*protocol.ServerMessage, error) {
	reply := make(chan *protocol.ServerMessage, 1)
	s.mu.Lock()
	s.lastID++
	message.RequestId = s.lastID
	s.pending[message.RequestId] = reply
	s.mu.Unlock()
	defer func() {
		s.mu.Lock()
		delete(s.pending, message.RequestId)
		s.mu.Unlock()
	}()

	data, err := proto.Marshal(message)
	if err != nil {
		return nil, fmt.Errorf("encode a message for the API: %w", err)
	}
	if err := s.write(data); err != nil {
		_ = s.conn.Close()
		return nil, fmt.Errorf("%w: %w", errChannelClosed, err)
	}

	timeout := time.NewTimer(channelRequestTimeout)
	defer timeout.Stop()
	select {
	case message := <-reply:
		return checkReply(message)
	case <-s.closed:
		select {
		case message := <-reply: // It arrived just before the connection closed.
			return checkReply(message)
		default:
			return nil, errChannelClosed
		}
	case <-timeout.C:
		_ = s.conn.Close()
		return nil, errors.New("the API did not answer in time")
	}
}

func (s *channelSession) write(data []byte) error {
	s.writeMu.Lock()
	defer s.writeMu.Unlock()
	if err := s.conn.SetWriteDeadline(time.Now().Add(channelRequestTimeout)); err != nil {
		return err
	}
	return s.conn.WriteMessage(websocket.BinaryMessage, data)
}

func checkReply(message *protocol.ServerMessage) (*protocol.ServerMessage, error) {
	switch payload := message.GetPayload().(type) {
	case *protocol.ServerMessage_Error:
		return nil, fmt.Errorf("the API rejected the request: %s", payload.Error.GetMessage())
	case *protocol.ServerMessage_JobLost:
		return nil, ErrJobLost
	case nil:
		return nil, errors.New("the API sent a reply this runner does not understand; upgrade the runner")
	default:
		return message, nil
	}
}
