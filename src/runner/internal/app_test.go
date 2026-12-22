package internal

import (
	"context"
	"testing"

	sharedio "github.com/reconmap/shared-lib/pkg/io"
)

type MockExecutor struct {
	ExecuteFunc func(name string, args ...string) ([]byte, []byte, error)
}

func (m *MockExecutor) Execute(name string, args ...string) ([]byte, []byte, error) {
	return m.ExecuteFunc(name, args...)
}

func (m *MockExecutor) ExecuteWith(_ context.Context, _ sharedio.ExecOptions, name string, args ...string) ([]byte, []byte, error) {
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
