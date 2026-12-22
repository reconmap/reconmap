package internal

import (
	"errors"
	"fmt"
	"github.com/reconmap/shared-lib/pkg/api"
	sharedio "github.com/reconmap/shared-lib/pkg/io"
	"github.com/reconmap/shared-lib/pkg/models"
	"net/http"
	"net/http/httptest"
	"strings"
	"sync/atomic"
	"testing"
	"time"
)

type MockExecutor struct {
	ExecuteFunc func(name string, args ...string) ([]byte, []byte, error)
}

func (m *MockExecutor) Execute(name string, args ...string) ([]byte, []byte, error) {
	return m.ExecuteFunc(name, args...)
}

func (m *MockExecutor) ExecuteWith(_ sharedio.ExecOptions, name string, args ...string) ([]byte, []byte, error) {
	return m.ExecuteFunc(name, args...)
}

func TestNewApp(t *testing.T) {
	app := NewApp()
	if app.muxRouter == nil {
		t.Error("Expected muxRouter to be initialized")
	}
	if app.Logger == nil {
		t.Error("Expected Logger to be initialized")
	}
}

func TestGetSystemInfo(t *testing.T) {
	app := NewApp()
	info := app.getSystemInfo("localhost:8080")

	if info.Hostname == "" {
		t.Error("Expected Hostname to be populated")
	}
	if info.Os == "" {
		t.Error("Expected Os to be populated")
	}
	if info.ListenAddress != "localhost:8080" {
		t.Errorf("Expected ListenAddress to be localhost:8080, got %s", info.ListenAddress)
	}
}

func TestStartSchedulesRecoversWhenTheApiIsDownAtStartup(t *testing.T) {
	var polls atomic.Int32
	server := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		if r.Method == http.MethodDelete {
			w.WriteHeader(http.StatusNoContent)
			return
		}
		if polls.Add(1) == 1 {
			w.WriteHeader(http.StatusServiceUnavailable)
			return
		}
		fmt.Fprint(w, `[{"id": 1, "commandId": "echo", "cronExpression": "once", "argumentValues": "echo hello"}]`)
	}))
	t.Cleanup(server.Close)

	executed := make(chan string, 1)
	app := NewApp()
	app.pollInterval = 10 * time.Millisecond
	app.accessToken = func() (string, error) { return "token", nil }
	app.Executor = &MockExecutor{ExecuteFunc: func(name string, args ...string) ([]byte, []byte, error) {
		executed <- name + " " + strings.Join(args, " ")
		return nil, nil, nil
	}}

	if err := app.startSchedules(t.Context(), server.URL); err != nil {
		t.Fatal(err)
	}

	select {
	case command := <-executed:
		if command != "echo hello" {
			t.Errorf("unexpected command %q", command)
		}
	case <-time.After(5 * time.Second):
		t.Fatal("the schedule was never run after the API came back")
	}
}

func TestSplitCommandLine(t *testing.T) {
	tests := map[string][]string{
		"nmap -oX - example.com":        {"nmap", "-oX", "-", "example.com"},
		"  echo   hello  ":              {"echo", "hello"},
		`echo "hello world" 'a b' c`:    {"echo", "hello world", "a b", "c"},
		"":                              nil,
		`tool --name="two words" --x=1`: {"tool", "--name=two words", "--x=1"},
	}
	for input, expected := range tests {
		got := splitCommandLine(input)
		if len(got) != len(expected) {
			t.Errorf("splitCommandLine(%q) = %q, want %q", input, got, expected)
			continue
		}
		for i := range got {
			if got[i] != expected[i] {
				t.Errorf("splitCommandLine(%q) = %q, want %q", input, got, expected)
			}
		}
	}
}

type scanTestRecorder struct {
	executed []string
	statuses []string
	uploads  []string
}

func newScanTestApp(t *testing.T, rec *scanTestRecorder, execErr error) *App {
	newApp := NewApp()
	app := &newApp
	app.accessToken = func() (string, error) { return "token", nil }
	app.Executor = &MockExecutor{ExecuteFunc: func(name string, args ...string) ([]byte, []byte, error) {
		rec.executed = append(rec.executed, name+" "+strings.Join(args, "|"))
		return []byte("<nmaprun/>"), nil, execErr
	}}
	app.reportTaskStatus = func(_, _ string, taskId int, status api.ScanTaskStatus) error {
		rec.statuses = append(rec.statuses, fmt.Sprintf("%d:%s:%s", taskId, status.Status, status.Error))
		return nil
	}
	app.getUsage = func(_, _, id string) (*models.CommandUsage, error) {
		return &models.CommandUsage{ID: id, OutputCapturingMode: "stdout"}, nil
	}
	app.uploadOutput = func(_, _ string, output api.CommandOutput) error {
		rec.uploads = append(rec.uploads, fmt.Sprintf("%s:%s:%d:%s", output.CommandUsageId, output.ProjectId, output.ScanRunTaskId, output.Content))
		return nil
	}
	return app
}

func newDeleteServer(t *testing.T) *httptest.Server {
	server := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		w.WriteHeader(http.StatusNoContent)
	}))
	t.Cleanup(server.Close)
	return server
}

func TestRunScheduleExecutesResolvedCommandAndUploadsOutput(t *testing.T) {
	rec := &scanTestRecorder{}
	app := newScanTestApp(t, rec, nil)
	server := newDeleteServer(t)

	app.runSchedule(models.CommandSchedule{
		ID: 1, CommandId: "nmap", CommandUsageId: "nmap-tcp-syn", ProjectId: "018f0000-0000-7000-8000-000000000007", ScanRunTaskId: 42,
		CronExpression: "once", ArgumentValues: "nmap -oX - example.com",
	}, server.URL)

	if len(rec.executed) != 1 || rec.executed[0] != "nmap -oX|-|example.com" {
		t.Errorf("unexpected executions: %v", rec.executed)
	}
	if len(rec.statuses) != 2 || rec.statuses[0] != "42:running:" || rec.statuses[1] != "42:succeeded:" {
		t.Errorf("unexpected statuses: %v", rec.statuses)
	}
	if len(rec.uploads) != 1 || rec.uploads[0] != "nmap-tcp-syn:018f0000-0000-7000-8000-000000000007:42:<nmaprun/>" {
		t.Errorf("unexpected uploads: %v", rec.uploads)
	}
}

func TestRunScheduleRefusesUnresolvedPlaceholders(t *testing.T) {
	rec := &scanTestRecorder{}
	app := newScanTestApp(t, rec, nil)
	server := newDeleteServer(t)

	app.runSchedule(models.CommandSchedule{
		ID: 2, CommandId: "nmap", ScanRunTaskId: 43, CronExpression: "once",
		ArgumentValues: "nmap -oX - {{{Host|||localhost}}}",
	}, server.URL)

	if len(rec.executed) != 0 {
		t.Errorf("command must not run, got %v", rec.executed)
	}
	if len(rec.statuses) != 1 || !strings.HasPrefix(rec.statuses[0], "43:failed:") {
		t.Errorf("expected a failed status, got %v", rec.statuses)
	}
}

func TestRunScheduleReportsExecutionFailure(t *testing.T) {
	rec := &scanTestRecorder{}
	app := newScanTestApp(t, rec, errors.New("boom"))
	server := newDeleteServer(t)

	app.runSchedule(models.CommandSchedule{
		ID: 3, CommandId: "nmap", CommandUsageId: "nmap-tcp-syn", ProjectId: "018f0000-0000-7000-8000-000000000007", ScanRunTaskId: 44,
		CronExpression: "once", ArgumentValues: "nmap example.com",
	}, server.URL)

	if len(rec.statuses) != 2 || rec.statuses[1] != "44:failed:boom" {
		t.Errorf("unexpected statuses: %v", rec.statuses)
	}
	if len(rec.uploads) != 0 {
		t.Errorf("nothing should be uploaded after a failure, got %v", rec.uploads)
	}
}
