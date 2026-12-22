package internal

import (
	"errors"
	"fmt"
	"os"
	"sync"
	"testing"
	"time"

	"github.com/reconmap/shared-lib/pkg/api"
	"github.com/reconmap/shared-lib/pkg/models"
)

// newTestTokenSource issues "token-1", "token-2"... valid for 30 minutes on a clock the test controls.
func newTestTokenSource(t *testing.T) (source *tokenSource, clock *time.Time, fetchErr *error) {
	t.Setenv("RMAP_SESSION_TOKEN", "") // restores the variable after the test
	now := time.Date(2026, 1, 1, 0, 0, 0, 0, time.UTC)
	var err error
	issued := 0
	source = newTokenSource(func() (string, time.Duration, error) {
		if err != nil {
			return "", 0, err
		}
		issued++
		return fmt.Sprintf("token-%d", issued), 30 * time.Minute, nil
	})
	source.now = func() time.Time { return now }
	return source, &now, &err
}

func expectToken(t *testing.T, source *tokenSource, expected string) {
	t.Helper()
	if token, err := source.Token(); err != nil || token != expected {
		t.Fatalf("expected %q, got %q, %v", expected, token, err)
	}
}

func TestTokenIsReusedThenRenewedBeforeExpiry(t *testing.T) {
	source, clock, _ := newTestTokenSource(t)

	expectToken(t, source, "token-1")
	*clock = clock.Add(28 * time.Minute)
	expectToken(t, source, "token-1")

	*clock = clock.Add(90 * time.Second) // 30 seconds left
	expectToken(t, source, "token-2")
	if exported := os.Getenv("RMAP_SESSION_TOKEN"); exported != "token-2" {
		t.Errorf("expected the renewed token to be exported, got %q", exported)
	}
}

func TestTokenRenewalFailure(t *testing.T) {
	source, clock, fetchErr := newTestTokenSource(t)
	expectToken(t, source, "token-1")
	*fetchErr = errors.New("keycloak is down")

	*clock = clock.Add(29*time.Minute + 30*time.Second)
	expectToken(t, source, "token-1") // still valid

	*clock = clock.Add(time.Minute)
	if token, err := source.Token(); err == nil {
		t.Fatalf("expected an error once the token expired, got %q", token)
	}

	*fetchErr = nil
	expectToken(t, source, "token-2")
}

func TestTokenIsFetchedOnceByConcurrentCallers(t *testing.T) {
	source, _, _ := newTestTokenSource(t)
	var wg sync.WaitGroup
	for range 20 {
		wg.Go(func() {
			if token, err := source.Token(); err != nil || token != "token-1" {
				t.Errorf("unexpected token %q, %v", token, err)
			}
		})
	}
	wg.Wait()
}

func TestRunScheduleUsesARenewedTokenAfterALongCommand(t *testing.T) {
	source, clock, _ := newTestTokenSource(t)
	app := newScanTestApp(t, &scanTestRecorder{}, nil)
	app.accessToken = source.Token
	app.Executor = &MockExecutor{ExecuteFunc: func(string, ...string) ([]byte, []byte, error) {
		*clock = clock.Add(2 * time.Hour)
		return []byte("output"), nil, nil
	}}

	var calls []string
	app.reportTaskStatus = func(_, token string, _ int, status api.ScanTaskStatus) error {
		calls = append(calls, status.Status+":"+token)
		return nil
	}
	app.getUsage = func(_, token, id string) (*models.CommandUsage, error) {
		calls = append(calls, "usage:"+token)
		return &models.CommandUsage{ID: id, OutputCapturingMode: "stdout"}, nil
	}
	app.uploadOutput = func(_, token string, _ api.CommandOutput) error {
		calls = append(calls, "upload:"+token)
		return nil
	}

	app.runSchedule(models.CommandSchedule{
		ID: 1, CommandUsageId: "nmap", ProjectId: "project", ScanRunTaskId: 1,
		CronExpression: "@daily", ArgumentValues: "nmap example.com",
	}, "http://api.example")

	expected := "[running:token-1 usage:token-2 upload:token-2 succeeded:token-2]"
	if got := fmt.Sprint(calls); got != expected {
		t.Errorf("expected %s, got %s", expected, got)
	}
}
