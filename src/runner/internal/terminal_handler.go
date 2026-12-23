package internal

import (
	"errors"
	"fmt"
	"math"
	"net/http"
	"os"
	"os/exec"
	"reconmap/runner/internal/configuration"
	"reconmap/runner/internal/protocol"
	"sync"
	"syscall"
	"unsafe"

	"github.com/creack/pty"
	"github.com/gorilla/websocket"
	sharedconfig "github.com/reconmap/shared-lib/pkg/configuration"
	"go.uber.org/zap"
	"google.golang.org/protobuf/proto"
)

const (
	bufferSizeBytes = 1024
)

var upgrader = websocket.Upgrader{
	ReadBufferSize:  bufferSizeBytes,
	WriteBufferSize: bufferSizeBytes,
}

type windowSize struct {
	Rows uint16
	Cols uint16
	X    uint16
	Y    uint16
}

// terminalConn sends messages to the browser. It is safe for concurrent use, unlike the connection it wraps.
type terminalConn struct {
	*websocket.Conn
	writeMu sync.Mutex
}

func (c *terminalConn) send(message *protocol.TerminalServerMessage) error {
	data, err := proto.Marshal(message)
	if err != nil {
		return err
	}
	c.writeMu.Lock()
	defer c.writeMu.Unlock()
	return c.WriteMessage(websocket.BinaryMessage, data)
}

func (c *terminalConn) trySendError(reason string) {
	message := &protocol.TerminalServerMessage{Payload: &protocol.TerminalServerMessage_Error{Error: reason}}
	if err := c.send(message); err != nil {
		logger.Error("Unable to write message", zap.Error(err))
	}
}

func handleWebsocket(w http.ResponseWriter, r *http.Request) {
	config, _ := sharedconfig.ReadConfig[configuration.Config]("config-reconmapd.json")

	err := CheckRequestToken(r)
	if err != nil {
		logger.Warnw("terminal authentication or authorization rejected", "remoteaddr", r.RemoteAddr, "reason", err.Error())
		status := http.StatusUnauthorized
		var accessDenied *terminalAccessDeniedError
		if errors.As(err, &accessDenied) {
			status = http.StatusForbidden
		}
		http.Error(w, http.StatusText(status), status)
		return
	}

	wsConn, err := UpgradeRequest(w, r)
	if err != nil {
		logger.Error(err)
		return
	}
	conn := &terminalConn{Conn: wsConn}

	l := logger.With("remoteaddr", r.RemoteAddr)

	params := r.URL.Query()

	cmd := exec.Command("/bin/bash", "-l")
	cmd.Dir = config.RunnerDirectory
	cmd.Env = append(os.Environ(),
		"LANG=en_GB.UTF-8",
		"TERM=xterm-256colors",
		"RMAP_SESSION_TOKEN="+params.Get("token"))

	ttyFile, err := pty.Start(cmd)
	if err != nil {
		l.Error("Unable to start pty/cmd", zap.Error(err))
		conn.trySendError(err.Error())
		if err := conn.Close(); err != nil {
			l.Error("Couldn't close connection", zap.Error(err))
		}
		return
	}
	defer func() {
		var err error
		if err = cmd.Process.Kill(); err != nil {
			l.Error("Couldn't kill process", zap.Error(err))
		}
		if _, err = cmd.Process.Wait(); err != nil {
			l.Error("Couldn't wait for process", zap.Error(err))
		}
		if err = ttyFile.Close(); err != nil {
			l.Error("Couldn't close tty", zap.Error(err))
		}
		if err = conn.Close(); err != nil {
			l.Error("Couldn't close connection", zap.Error(err))
		}
	}()

	go sendTtyBuffer(l, ttyFile, conn)

	for {
		err := receiveWsBuffer(l, conn, ttyFile)
		if err != nil {
			l.Error("unable to read from conn (%w)", err)
			break
		}
	}
}

func sendTtyBuffer(l *zap.SugaredLogger, ttyFile *os.File, conn *terminalConn) {
	for {
		buf := make([]byte, bufferSizeBytes)
		read, err := ttyFile.Read(buf)
		if err != nil {
			l.Errorf("unable to read from tty (%w)", err)
			return
		}
		message := &protocol.TerminalServerMessage{Payload: &protocol.TerminalServerMessage_Output{Output: buf[:read]}}
		if err := conn.send(message); err != nil {
			l.Errorf("unable to write to the browser: %v", err)
			return
		}
	}
}

func receiveWsBuffer(l *zap.SugaredLogger, conn *terminalConn, ttyFile *os.File) error {
	messageType, data, err := conn.ReadMessage()
	if err != nil {
		if websocket.IsCloseError(err,
			websocket.CloseNormalClosure,   // Normal.
			websocket.CloseAbnormalClosure, // OpenSSH killed proxy client.
		) {
			return fmt.Errorf("received closed error (%w)", err)
		}

		return fmt.Errorf("unable to read the next message (%w)", err)
	}

	if messageType != websocket.BinaryMessage {
		conn.trySendError("Unexpected text message")
		return errors.New("unexpected text message")
	}

	message := &protocol.TerminalClientMessage{}
	if err := proto.Unmarshal(data, message); err != nil {
		conn.trySendError("Unable to decode message")
		return fmt.Errorf("unable to decode message (%w)", err)
	}

	switch payload := message.GetPayload().(type) {
	case *protocol.TerminalClientMessage_Input:
		if _, err := ttyFile.Write(payload.Input); err != nil {
			l.Errorf("unable to write to tty (%v)", err)
		}
	case *protocol.TerminalClientMessage_Resize:
		winSize, err := toWindowSize(payload.Resize)
		if err != nil {
			conn.trySendError("Invalid resize message: " + err.Error())
			return err
		}
		resizeTerminal(l, winSize, ttyFile)
	default:
		l.Warn("ignoring a terminal message this runner does not understand")
	}

	return nil
}

func toWindowSize(size *protocol.TerminalSize) (windowSize, error) {
	rows, cols := size.GetRows(), size.GetCols()
	if rows == 0 || cols == 0 || rows > math.MaxUint16 || cols > math.MaxUint16 {
		return windowSize{}, fmt.Errorf("terminal size out of range: %d rows, %d columns", rows, cols)
	}
	return windowSize{Rows: uint16(rows), Cols: uint16(cols)}, nil
}

// #nosec G103
// getString converts byte slice to a string without memory allocation.
// See https://groups.google.com/forum/#!msg/Golang-Nuts/ENgbUzYvCuU/90yGx7GUAgAJ
func resizeTerminal(l *zap.SugaredLogger, winSize windowSize, ttyFile *os.File) {
	l.Info("Resizing terminal", zap.Uint16("rows", winSize.Rows), zap.Uint16("cols", winSize.Cols))
	_, _, errno := syscall.Syscall(
		syscall.SYS_IOCTL,
		ttyFile.Fd(),
		syscall.TIOCSWINSZ,
		uintptr(unsafe.Pointer(&winSize)),
	)
	if errno != 0 {
		l.Error("unable to resize terminal", zap.Error(errno))
	}
}
