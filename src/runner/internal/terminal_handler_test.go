package internal

import (
	"encoding/hex"
	"net/http"
	"net/http/httptest"
	"os/exec"
	"reconmap/runner/internal/protocol"
	"strings"
	"testing"
	"time"

	"github.com/creack/pty"
	"github.com/gorilla/websocket"
	"google.golang.org/protobuf/proto"
)

// The dashboard's terminalProtocol.test.ts checks the same bytes, so that both ends agree on them.
const (
	inputFrame  = "0a036c730d"        // input "ls\r"
	resizeFrame = "1204081810" + "50" // resize to 24 rows, 80 columns
	outputFrame = "0a03e29ca8"        // output "✨"
	errorFrame  = "1204626f6f6d"      // error "boom"
)

func TestTerminalFramesMatchTheDashboard(t *testing.T) {
	frames := map[string]proto.Message{
		inputFrame: &protocol.TerminalClientMessage{Payload: &protocol.TerminalClientMessage_Input{Input: []byte("ls\r")}},
		resizeFrame: &protocol.TerminalClientMessage{Payload: &protocol.TerminalClientMessage_Resize{
			Resize: &protocol.TerminalSize{Rows: 24, Cols: 80},
		}},
		outputFrame: &protocol.TerminalServerMessage{Payload: &protocol.TerminalServerMessage_Output{Output: []byte("✨")}},
		errorFrame:  &protocol.TerminalServerMessage{Payload: &protocol.TerminalServerMessage_Error{Error: "boom"}},
	}
	for expected, message := range frames {
		data, err := proto.Marshal(message)
		if err != nil || hex.EncodeToString(data) != expected {
			t.Errorf("%v encodes to %x, %v; want %s", message, data, err, expected)
		}
	}
}

func TestToWindowSizeRejectsSizesOutOfRange(t *testing.T) {
	if size, err := toWindowSize(&protocol.TerminalSize{Rows: 24, Cols: 80}); err != nil || size.Rows != 24 || size.Cols != 80 {
		t.Errorf("unexpected size %+v, %v", size, err)
	}
	for _, size := range []*protocol.TerminalSize{{}, {Rows: 24}, {Rows: 24, Cols: 65536}} {
		if _, err := toWindowSize(size); err == nil {
			t.Errorf("expected %v to be rejected", size)
		}
	}
}

// dialTerminal connects to a terminal running a shell, without the authentication of /term.
func dialTerminal(t *testing.T) *websocket.Conn {
	t.Helper()
	server := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		wsConn, err := upgrader.Upgrade(w, r, nil)
		if err != nil {
			t.Error(err)
			return
		}
		conn := &terminalConn{Conn: wsConn}
		defer conn.Close()
		cmd := exec.Command("/bin/sh")
		ttyFile, err := pty.Start(cmd)
		if err != nil {
			t.Error(err)
			return
		}
		defer func() {
			_ = cmd.Process.Kill()
			_ = cmd.Wait()
			_ = ttyFile.Close()
		}()
		go sendTtyBuffer(logger, ttyFile, conn)
		for receiveWsBuffer(logger, conn, ttyFile) == nil {
		}
	}))
	t.Cleanup(server.Close)

	conn, _, err := websocket.DefaultDialer.Dial("ws"+strings.TrimPrefix(server.URL, "http"), nil)
	if err != nil {
		t.Fatal(err)
	}
	t.Cleanup(func() { _ = conn.Close() })
	if err := conn.SetReadDeadline(time.Now().Add(10 * time.Second)); err != nil {
		t.Fatal(err)
	}
	return conn
}

func sendFrame(t *testing.T, conn *websocket.Conn, frame string) {
	t.Helper()
	data, err := hex.DecodeString(frame)
	if err != nil {
		t.Fatal(err)
	}
	if err := conn.WriteMessage(websocket.BinaryMessage, data); err != nil {
		t.Fatal(err)
	}
}

func readTerminalMessage(t *testing.T, conn *websocket.Conn) *protocol.TerminalServerMessage {
	t.Helper()
	messageType, data, err := conn.ReadMessage()
	if err != nil || messageType != websocket.BinaryMessage {
		t.Fatalf("unexpected message of type %d, %v", messageType, err)
	}
	message := &protocol.TerminalServerMessage{}
	if err := proto.Unmarshal(data, message); err != nil {
		t.Fatal(err)
	}
	return message
}

func TestTerminalRunsInputAndAppliesResizes(t *testing.T) {
	conn := dialTerminal(t)
	sendFrame(t, conn, resizeFrame)
	data, err := proto.Marshal(&protocol.TerminalClientMessage{
		Payload: &protocol.TerminalClientMessage_Input{Input: []byte("stty size\r")},
	})
	if err != nil {
		t.Fatal(err)
	}
	sendFrame(t, conn, hex.EncodeToString(data))

	var output strings.Builder
	for !strings.Contains(output.String(), "24 80") {
		output.Write(readTerminalMessage(t, conn).GetOutput())
	}
}

func TestTerminalRejectsTheFormerProtocol(t *testing.T) {
	conn := dialTerminal(t)
	sendFrame(t, conn, "006c730d") // 0x00 + "ls\r"

	for {
		if message := readTerminalMessage(t, conn); message.GetError() != "" {
			return
		}
	}
}
