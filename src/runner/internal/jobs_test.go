package internal

import (
	"context"
	"errors"
	"fmt"
	"strings"
	"sync"
	"sync/atomic"
	"testing"
	"time"

	"github.com/reconmap/shared-lib/pkg/api"
	sharedio "github.com/reconmap/shared-lib/pkg/io"
	"github.com/reconmap/shared-lib/pkg/models"
)

type jobRecorder struct {
	executed []string
	results  []string
	uploads  []string
}

func newJobTestApp(t *testing.T, rec *jobRecorder, execErr error) *App {
	t.Helper()
	newApp := NewApp()
	app := &newApp
	app.pollInterval = 5 * time.Millisecond
	app.reportRetryInterval = time.Millisecond
	app.accessToken = func() (string, error) { return "token", nil }
	app.Executor = &MockExecutor{ExecuteFunc: func(name string, args ...string) ([]byte, []byte, error) {
		rec.executed = append(rec.executed, name+" "+strings.Join(args, "|"))
		return []byte("<nmaprun/>"), nil, execErr
	}}
	app.renewJobLease = func(_, _ string, _ int) error { return nil }
	app.reportJobResult = func(_, _ string, jobId int, result api.JobResult) error {
		rec.results = append(rec.results, fmt.Sprintf("%d:%s:%s", jobId, result.Status, result.Error))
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

func newJob(commandLine string) models.Job {
	return models.Job{ID: 1, CommandUsageId: "nmap-tcp-syn", ProjectId: "p1", ScanRunTaskId: 42, LeaseSeconds: 300, CommandLine: commandLine}
}

func expect(t *testing.T, what string, got []string, expected ...string) {
	t.Helper()
	if fmt.Sprint(got) != fmt.Sprint(expected) {
		t.Errorf("unexpected %s: %q, want %q", what, got, expected)
	}
}

func TestRunJobExecutesTheCommandAndUploadsItsOutput(t *testing.T) {
	rec := &jobRecorder{}
	newJobTestApp(t, rec, nil).runJob(t.Context(), newJob("nmap -oX - example.com"), "")

	expect(t, "executions", rec.executed, "nmap -oX|-|example.com")
	expect(t, "uploads", rec.uploads, "nmap-tcp-syn:p1:42:<nmaprun/>")
	expect(t, "results", rec.results, "1:succeeded:")
}

func TestRunJobRefusesUnresolvedPlaceholders(t *testing.T) {
	rec := &jobRecorder{}
	newJobTestApp(t, rec, nil).runJob(t.Context(), newJob("nmap -oX - {{{Host|||localhost}}}"), "")

	expect(t, "executions", rec.executed)
	if len(rec.results) != 1 || !strings.HasPrefix(rec.results[0], "1:failed:") {
		t.Errorf("expected a failed result, got %v", rec.results)
	}
}

func TestRunJobReportsExecutionFailure(t *testing.T) {
	rec := &jobRecorder{}
	newJobTestApp(t, rec, errors.New("boom")).runJob(t.Context(), newJob("nmap example.com"), "")

	expect(t, "results", rec.results, "1:failed:boom")
	expect(t, "uploads", rec.uploads)
}

func TestRunJobKeepsReportingTheResultWhileTheApiIsDown(t *testing.T) {
	app := newJobTestApp(t, &jobRecorder{}, nil)
	attempts := 0
	app.reportJobResult = func(string, string, int, api.JobResult) error {
		if attempts++; attempts < 3 {
			return errors.New("connection refused")
		}
		return nil
	}

	app.runJob(t.Context(), newJob("nmap example.com"), "")

	if attempts != 3 {
		t.Errorf("expected 3 attempts, got %d", attempts)
	}
}

func TestRunJobStopsTheCommandWhenItsLeaseIsLost(t *testing.T) {
	tests := map[string]error{
		"the API took the job away":           api.ErrJobLost,
		"the API is unreachable for too long": errors.New("connection refused"),
	}
	for name, renewErr := range tests {
		t.Run(name, func(t *testing.T) {
			rec := &jobRecorder{}
			app := newJobTestApp(t, rec, nil)
			app.Executor = &sharedio.DefaultExecutor{}
			app.renewJobLease = func(string, string, int) error { return renewErr }
			job := newJob("sleep 30")
			job.LeaseSeconds = 1

			start := time.Now()
			app.runJob(t.Context(), job, "")

			if elapsed := time.Since(start); elapsed > 10*time.Second {
				t.Errorf("the command kept running for %s", elapsed)
			}
			expect(t, "results", rec.results)
			expect(t, "uploads", rec.uploads)
		})
	}
}

func TestRunJobOutlivesItsFirstLeaseWhenRenewed(t *testing.T) {
	rec := &jobRecorder{}
	app := newJobTestApp(t, rec, nil)
	app.Executor = &sharedio.DefaultExecutor{}
	job := newJob("sleep 2")
	job.LeaseSeconds = 1

	app.runJob(t.Context(), job, "")

	expect(t, "results", rec.results, "1:succeeded:")
}

func TestProcessJobsRecoversFromClaimErrorsAndLimitsConcurrency(t *testing.T) {
	const jobs, limit = 6, 2
	app := newJobTestApp(t, &jobRecorder{}, nil)
	ctx, stop := context.WithCancel(t.Context())
	defer stop()

	claims := 0
	app.claimJob = func(string, string) (*models.Job, error) {
		claims++ // only called by the claiming loop
		if claims == 1 {
			return nil, errors.New("the API is down")
		}
		if claims > jobs+1 {
			return nil, nil
		}
		job := newJob("echo")
		job.ID = claims
		return &job, nil
	}
	var running, peak atomic.Int32
	app.Executor = &MockExecutor{ExecuteFunc: func(string, ...string) ([]byte, []byte, error) {
		peak.Store(max(peak.Load(), running.Add(1)))
		time.Sleep(20 * time.Millisecond)
		running.Add(-1)
		return nil, nil, nil
	}}
	app.uploadOutput = func(string, string, api.CommandOutput) error { return nil }
	var mu sync.Mutex
	done := map[int]bool{}
	app.reportJobResult = func(_, _ string, jobId int, _ api.JobResult) error {
		mu.Lock()
		defer mu.Unlock()
		if done[jobId] = true; len(done) == jobs {
			stop()
		}
		return nil
	}

	app.processJobs(ctx, "", limit)

	if len(done) != jobs {
		t.Errorf("expected %d jobs to finish, got %d", jobs, len(done))
	}
	if peak.Load() != limit {
		t.Errorf("expected %d jobs at once, got %d", limit, peak.Load())
	}
}

func TestStoppingTheRunnerFailsItsJobs(t *testing.T) {
	rec := &jobRecorder{}
	app := newJobTestApp(t, rec, nil)
	app.Executor = &sharedio.DefaultExecutor{}
	ctx, stop := context.WithCancel(t.Context())
	claimed := false
	app.claimJob = func(string, string) (*models.Job, error) {
		if claimed {
			return nil, nil
		}
		claimed = true
		time.AfterFunc(50*time.Millisecond, stop)
		job := newJob("sleep 30")
		return &job, nil
	}

	app.processJobs(ctx, "", 1)

	expect(t, "results", rec.results, "1:failed:"+errRunnerStopped.Error())
}
