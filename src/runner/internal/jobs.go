package internal

import (
	"context"
	"errors"
	"fmt"
	"os"
	"path/filepath"
	"strings"
	"sync"
	"time"

	"github.com/reconmap/shared-lib/pkg/api"
	sharedio "github.com/reconmap/shared-lib/pkg/io"
	"github.com/reconmap/shared-lib/pkg/models"
)

const (
	defaultMaxConcurrentJobs = 5

	// A lease is renewed this many times during its lifetime, so that some renewals can fail.
	renewalsPerLease = 5
)

var errRunnerStopped = errors.New("the runner was stopped while running this job")

// processJobs claims jobs from the API and runs up to maxConcurrentJobs at a time, until ctx is done
// and the jobs it was running have ended. A failed claim is retried at the next poll.
func (app *App) processJobs(ctx context.Context, restApiUrl string, maxConcurrentJobs int) {
	var running sync.WaitGroup
	defer running.Wait()

	slots := make(chan struct{}, maxConcurrentJobs)
	slotFreed := make(chan struct{}, 1)

	// claimAll takes jobs until every slot is busy or nothing is queued.
	claimAll := func() {
		for ctx.Err() == nil {
			select {
			case slots <- struct{}{}:
			default:
				return
			}

			job, err := app.claimNext(restApiUrl)
			if err != nil {
				app.Logger.Errorf("unable to claim a job: %v", err)
			}
			if job == nil {
				<-slots
				return
			}

			running.Go(func() {
				defer func() {
					<-slots
					select {
					case slotFreed <- struct{}{}:
					default:
					}
				}()
				app.runJob(ctx, *job, restApiUrl)
			})
		}
	}

	pollTicker := time.NewTicker(app.pollInterval)
	defer pollTicker.Stop()
	for {
		claimAll()
		select {
		case <-ctx.Done():
			return
		case <-pollTicker.C:
		case <-slotFreed:
		}
	}
}

func (app *App) claimNext(restApiUrl string) (*models.Job, error) {
	accessToken, err := app.accessToken()
	if err != nil {
		return nil, err
	}
	return app.claimJob(restApiUrl, accessToken)
}

// runJob runs a claimed job and reports its result. If the lease is lost, the command is killed and nothing
// is reported: by then the API has failed the job, and someone may be running it again.
func (app *App) runJob(ctx context.Context, job models.Job, restApiUrl string) {
	app.Logger.Infof("running job %d (%s)", job.ID, job.CommandLine)

	jobCtx, release := app.holdLease(ctx, job, restApiUrl)
	defer release()

	commitSha, err := app.executeJob(jobCtx, job, restApiUrl)
	if errors.Is(context.Cause(jobCtx), api.ErrJobLost) {
		app.Logger.Errorf("job %d was stopped because its lease was lost", job.ID)
		return
	}

	result := api.JobResult{Status: api.JobSucceeded, CommitSha: commitSha}
	if err != nil {
		if ctx.Err() != nil {
			err = errRunnerStopped
		}
		app.Logger.Errorf("job %d failed with '%s'", job.ID, err)
		result = api.JobResult{Status: api.JobFailed, Error: err.Error(), CommitSha: commitSha}
	}
	app.reportResult(jobCtx, job, restApiUrl, result)
}

// holdLease renews the job's lease until release is called. The returned context is cancelled, with
// api.ErrJobLost as its cause, when the API takes the job away or could not be reached for a whole lease.
func (app *App) holdLease(ctx context.Context, job models.Job, restApiUrl string) (context.Context, func()) {
	lease := time.Duration(job.LeaseSeconds) * time.Second
	jobCtx, cancel := context.WithCancelCause(ctx)
	expiry := time.AfterFunc(lease, func() { cancel(api.ErrJobLost) })

	go func() {
		ticker := time.NewTicker(max(lease/renewalsPerLease, time.Millisecond))
		defer ticker.Stop()
		for {
			select {
			case <-jobCtx.Done():
				return
			case <-ticker.C:
			}

			requestedAt := time.Now()
			err := app.renewLease(restApiUrl, job.ID)
			switch {
			case err == nil:
				expiry.Reset(lease - time.Since(requestedAt))
			case errors.Is(err, api.ErrJobLost):
				cancel(err)
				return
			default:
				app.Logger.Warnf("unable to renew the lease of job %d: %v", job.ID, err)
			}
		}
	}()

	return jobCtx, func() {
		expiry.Stop()
		cancel(nil)
	}
}

func (app *App) renewLease(restApiUrl string, jobId int) error {
	accessToken, err := app.accessToken()
	if err != nil {
		return err
	}
	return app.renewJobLease(restApiUrl, accessToken, jobId)
}

// reportResult keeps trying to deliver the result for as long as the lease is held, so that a brief API
// outage does not turn a finished job into a lost one.
func (app *App) reportResult(jobCtx context.Context, job models.Job, restApiUrl string, result api.JobResult) {
	for {
		accessToken, err := app.accessToken()
		if err == nil {
			err = app.reportJobResult(restApiUrl, accessToken, job.ID, result)
		}
		if err == nil {
			return
		}
		app.Logger.Errorf("unable to report the result of job %d: %v", job.ID, err)
		if errors.Is(err, api.ErrJobLost) {
			return
		}

		select {
		case <-jobCtx.Done():
			return
		case <-time.After(app.reportRetryInterval):
		}
	}
}

// executeJob runs the job's command and uploads its output. For repository jobs the command runs
// inside a fresh clone, and the cloned commit is returned.
func (app *App) executeJob(ctx context.Context, job models.Job, restApiUrl string) (string, error) {
	// A command line with unreplaced placeholders (e.g. "{{{Host}}}") or no executable must never be run.
	if strings.Contains(job.CommandLine, "{{{") {
		return "", fmt.Errorf("command line has unresolved placeholders: %s", job.CommandLine)
	}
	parts := splitCommandLine(job.CommandLine)
	if len(parts) == 0 {
		return "", fmt.Errorf("job %d has no command to run", job.ID)
	}

	var workDir, commitSha string
	if job.RepositoryId != "" {
		repo, err := app.cloneRepository(ctx, restApiUrl, job.RepositoryId)
		if repo != nil {
			defer os.RemoveAll(repo.Dir)
		}
		if err != nil {
			return "", err
		}
		workDir, commitSha = repo.Dir, repo.CommitSha
	}

	stdout, stderr, err := app.Executor.ExecuteWith(ctx, sharedio.ExecOptions{Dir: workDir}, parts[0], parts[1:]...)
	if err != nil {
		return commitSha, err
	}
	if ctx.Err() != nil {
		return commitSha, ctx.Err()
	}
	app.Logger.Debug(string(stdout))
	app.Logger.Debug(string(stderr))

	return commitSha, app.uploadJobOutput(job, restApiUrl, workDir, commitSha, stdout)
}

func (app *App) uploadJobOutput(job models.Job, restApiUrl string, workDir string, commitSha string, stdout []byte) error {
	if job.CommandUsageId == "" || job.ProjectId == "" {
		return nil
	}

	accessToken, err := app.accessToken()
	if err != nil {
		return err
	}
	usage, err := app.getUsage(restApiUrl, accessToken, job.CommandUsageId)
	if err != nil {
		return fmt.Errorf("unable to look up command usage %s: %w", job.CommandUsageId, err)
	}

	var content []byte
	fileName := usage.OutputFilename
	switch usage.OutputCapturingMode {
	case "stdout":
		content = stdout
		if fileName == "" {
			fileName = usage.ID + ".out"
		}
	case "file":
		content, err = os.ReadFile(filepath.Join(workDir, usage.OutputFilename))
		if err != nil {
			return fmt.Errorf("unable to read command output file: %w", err)
		}
	default:
		return nil
	}

	output := api.CommandOutput{
		CommandUsageId: usage.ID,
		ProjectId:      job.ProjectId,
		RepositoryId:   job.RepositoryId,
		CommitSha:      commitSha,
		ScanRunTaskId:  job.ScanRunTaskId,
		FileName:       fileName,
		Content:        content,
	}
	if err := app.uploadOutput(restApiUrl, accessToken, output); err != nil {
		return fmt.Errorf("unable to upload command output: %w", err)
	}

	return nil
}
