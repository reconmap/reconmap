package internal

import (
	"context"
	"errors"
	"net/http"
	"net/http/httptest"
	"reconmap/runner/internal/protocol"
	"strings"
	"sync/atomic"
	"testing"
	"time"
	"unicode/utf8"

	"github.com/gorilla/websocket"
	"google.golang.org/protobuf/proto"
)

func TestChannelURL(t *testing.T) {
	tests := map[string]string{
		"http://localhost:5510/api":         "ws://localhost:5510/api/runners/channel",
		"https://reconmap.example.com/api/": "wss://reconmap.example.com/api/runners/channel",
	}
	for input, expected := range tests {
		if got, err := channelURL(input); err != nil || got != expected {
			t.Errorf("channelURL(%q) = %q, %v; want %q", input, got, err, expected)
		}
	}
	for _, input := range []string{"", "localhost:5510/api", "ftp://example.com"} {
		if _, err := channelURL(input); err == nil {
			t.Errorf("expected %q to be rejected", input)
		}
	}
}

func send(t *testing.T, conn *websocket.Conn, message *protocol.ServerMessage) {
	data, err := proto.Marshal(message)
	if err != nil {
		t.Error(err)
	}
	_ = conn.WriteMessage(websocket.BinaryMessage, data)
}

// startChannel connects a channel to a fake API that acknowledges boots and pings, and gives handle the rest.
// It returns the channel and the number of boots received.
func startChannel(t *testing.T, handle func(conn *websocket.Conn, message *protocol.RunnerMessage)) (*serverChannel, *atomic.Int32) {
	t.Helper()
	boots := &atomic.Int32{}
	server := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		if r.URL.Path != "/api/runners/channel" || r.Header.Get("Authorization") != "Bearer token" {
			http.Error(w, "forbidden", http.StatusForbidden)
			return
		}
		upgrader := websocket.Upgrader{}
		conn, err := upgrader.Upgrade(w, r, nil)
		if err != nil {
			t.Error(err)
			return
		}
		defer conn.Close()
		for {
			_, data, err := conn.ReadMessage()
			if err != nil {
				return
			}
			message := &protocol.RunnerMessage{}
			if err := proto.Unmarshal(data, message); err != nil {
				t.Error(err)
				return
			}
			switch {
			case message.GetBoot() != nil:
				boots.Add(1)
				fallthrough
			case message.GetPing() != nil:
				send(t, conn, &protocol.ServerMessage{
					RequestId: message.GetRequestId(),
					Payload:   &protocol.ServerMessage_Ack{Ack: &protocol.Ack{}},
				})
			default:
				handle(conn, message)
			}
		}
	}))
	t.Cleanup(server.Close)

	url, err := channelURL(server.URL + "/api")
	if err != nil {
		t.Fatal(err)
	}
	channel := newServerChannel(func() (string, error) { return "token", nil })
	ctx, stop := context.WithCancel(t.Context())
	ended := make(chan struct{})
	go func() {
		defer close(ended)
		channel.run(ctx, url, &protocol.Boot{Hostname: "test"})
	}()
	t.Cleanup(func() {
		stop()
		select {
		case <-ended:
		case <-time.After(5 * time.Second):
			t.Error("the channel did not stop")
		}
	})
	waitForJobSignal(t, channel) // Sent when it connects.
	return channel, boots
}

func waitForJobSignal(t *testing.T, channel *serverChannel) {
	t.Helper()
	select {
	case <-channel.jobAvailable:
	case <-time.After(5 * time.Second):
		t.Fatal("no job signal")
	}
}

func TestChannelRequests(t *testing.T) {
	jobs := []*protocol.Job{{Id: 7, CommandLine: "nmap x", LeaseSeconds: 300}}
	channel, _ := startChannel(t, func(conn *websocket.Conn, message *protocol.RunnerMessage) {
		reply := &protocol.ServerMessage{RequestId: message.GetRequestId()}
		switch payload := message.GetPayload().(type) {
		case *protocol.RunnerMessage_ClaimJob:
			if len(jobs) > 0 {
				reply.Payload = &protocol.ServerMessage_Job{Job: jobs[0]}
				jobs = nil
			} else {
				reply.Payload = &protocol.ServerMessage_NoJob{NoJob: &protocol.NoJob{}}
			}
		case *protocol.RunnerMessage_RenewLease:
			if payload.RenewLease.GetJobId() == 7 {
				reply.Payload = &protocol.ServerMessage_Ack{Ack: &protocol.Ack{}}
			} else {
				reply.Payload = &protocol.ServerMessage_JobLost{JobLost: &protocol.JobLost{}}
			}
		case *protocol.RunnerMessage_JobResult:
			reply.Payload = &protocol.ServerMessage_Error{Error: &protocol.Error{Message: "database down"}}
		}
		send(t, conn, reply)
	})

	if job, err := channel.claimJob(); err != nil || job.GetId() != 7 || job.GetCommandLine() != "nmap x" {
		t.Errorf("unexpected job %v, %v", job, err)
	}
	if job, err := channel.claimJob(); job != nil || err != nil {
		t.Errorf("expected no job, got %v, %v", job, err)
	}
	if err := channel.renewJobLease(7); err != nil {
		t.Error(err)
	}
	if err := channel.renewJobLease(8); !errors.Is(err, ErrJobLost) {
		t.Errorf("expected ErrJobLost, got %v", err)
	}
	err := channel.reportJobResult(&protocol.JobResult{JobId: 7})
	if err == nil || errors.Is(err, ErrJobLost) || !strings.Contains(err.Error(), "database down") {
		t.Errorf("an API failure must not look like a lost job, got %v", err)
	}
}

func TestChannelMatchesRepliesThatArriveOutOfOrder(t *testing.T) {
	var held *protocol.RunnerMessage
	channel, _ := startChannel(t, func(conn *websocket.Conn, message *protocol.RunnerMessage) {
		if held == nil {
			held = message
			return
		}
		for _, request := range []*protocol.RunnerMessage{message, held} {
			reply := &protocol.ServerMessage{RequestId: request.GetRequestId()}
			if request.GetRenewLease().GetJobId() == 1 {
				reply.Payload = &protocol.ServerMessage_Ack{Ack: &protocol.Ack{}}
			} else {
				reply.Payload = &protocol.ServerMessage_JobLost{JobLost: &protocol.JobLost{}}
			}
			send(t, conn, reply)
		}
	})

	kept := make(chan error, 1)
	go func() { kept <- channel.renewJobLease(1) }()
	if err := channel.renewJobLease(2); !errors.Is(err, ErrJobLost) {
		t.Errorf("expected job 2 to be lost, got %v", err)
	}
	if err := <-kept; err != nil {
		t.Errorf("expected job 1 to be kept, got %v", err)
	}
}

func TestChannelSignalsAvailableJobs(t *testing.T) {
	channel, _ := startChannel(t, func(conn *websocket.Conn, message *protocol.RunnerMessage) {
		send(t, conn, &protocol.ServerMessage{
			Payload: &protocol.ServerMessage_JobAvailable{JobAvailable: &protocol.JobAvailable{}},
		})
		send(t, conn, &protocol.ServerMessage{
			RequestId: message.GetRequestId(),
			Payload:   &protocol.ServerMessage_Ack{Ack: &protocol.Ack{}},
		})
	})

	if err := channel.renewJobLease(1); err != nil {
		t.Fatal(err)
	}
	waitForJobSignal(t, channel)
}

func TestChannelReconnectsAndBootsOnlyOnce(t *testing.T) {
	channel, boots := startChannel(t, func(conn *websocket.Conn, _ *protocol.RunnerMessage) {
		_ = conn.Close() // Without answering.
	})

	if err := channel.renewJobLease(1); !errors.Is(err, errChannelClosed) {
		t.Errorf("expected errChannelClosed, got %v", err)
	}
	waitForJobSignal(t, channel) // It connected again.
	if got := boots.Load(); got != 1 {
		t.Errorf("expected one boot, got %d", got)
	}
}

func TestChannelRequestsFailWhileDisconnected(t *testing.T) {
	channel := newServerChannel(func() (string, error) { return "token", nil })
	if _, err := channel.claimJob(); !errors.Is(err, errChannelClosed) {
		t.Errorf("expected errChannelClosed, got %v", err)
	}
}

func TestJobErrorTextCanAlwaysBeSent(t *testing.T) {
	text := jobErrorText(errors.New("bad \xff\x00 output " + strings.Repeat("é", maxJobErrorBytes)))
	if !utf8.ValidString(text) || strings.Contains(text, "\x00") || len(text) > maxJobErrorBytes+8 {
		t.Errorf("unexpected text of %d bytes: %.40q", len(text), text)
	}
	if _, err := proto.Marshal(&protocol.JobResult{Error: text}); err != nil {
		t.Error(err)
	}
}
