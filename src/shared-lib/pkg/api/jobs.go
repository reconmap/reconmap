package api

import (
	"bytes"
	"context"
	"encoding/json"
	"errors"
	"fmt"
	"io"
	"net/http"
	"time"

	"github.com/reconmap/shared-lib/pkg/models"
)

const (
	JobSucceeded = "succeeded"
	JobFailed    = "failed"

	jobRequestTimeout = 30 * time.Second
)

// ErrJobLost means the job no longer belongs to this runner, which must stop working on it.
var ErrJobLost = errors.New("the job no longer belongs to this runner")

// JobResult is how a job ended.
type JobResult struct {
	Status string `json:"status"`
	// Error is only sent for failed jobs.
	Error string `json:"error,omitempty"`
	// CommitSha is the commit a repository scan ran against, if any.
	CommitSha string `json:"commitSha,omitempty"`
}

// postJob sends a request to the jobs API and returns the status code and body of a 2xx response.
func postJob(url string, accessToken string, payload any) (int, []byte, error) {
	var body io.Reader
	if payload != nil {
		marshalled, err := json.Marshal(payload)
		if err != nil {
			return 0, nil, err
		}
		body = bytes.NewReader(marshalled)
	}

	ctx, cancel := context.WithTimeout(context.Background(), jobRequestTimeout)
	defer cancel()
	req, err := http.NewRequestWithContext(ctx, http.MethodPost, url, body)
	if err != nil {
		return 0, nil, err
	}
	req.Header.Set("Authorization", "Bearer "+accessToken)
	req.Header.Set("Content-Type", "application/json")

	response, err := DefaultHTTPClient.Do(req)
	if err != nil {
		return 0, nil, err
	}
	defer response.Body.Close()
	content, err := io.ReadAll(response.Body)
	if err != nil {
		return 0, nil, err
	}

	switch {
	case response.StatusCode == http.StatusConflict:
		return 0, nil, ErrJobLost
	case response.StatusCode < 200 || response.StatusCode >= 300:
		return 0, nil, fmt.Errorf("unexpected status code from API: %s %s", response.Status, content)
	}
	return response.StatusCode, content, nil
}

// ClaimJob leases the next queued job to this runner. It returns nil when nothing is queued.
func ClaimJob(apiBaseUri string, accessToken string) (*models.Job, error) {
	status, content, err := postJob(apiBaseUri+"/jobs/claim", accessToken, nil)
	if err != nil || status == http.StatusNoContent {
		return nil, err
	}
	job := &models.Job{}
	if err := json.Unmarshal(content, job); err != nil {
		return nil, fmt.Errorf("unable to decode the claimed job: %w", err)
	}
	return job, nil
}

// RenewJobLease keeps a running job assigned to this runner. It returns ErrJobLost if it no longer is.
func RenewJobLease(apiBaseUri string, accessToken string, jobId int) error {
	_, _, err := postJob(fmt.Sprintf("%s/jobs/%d/lease", apiBaseUri, jobId), accessToken, nil)
	return err
}

// ReportJobResult tells the API how a job ended. It returns ErrJobLost if the job is not this runner's.
func ReportJobResult(apiBaseUri string, accessToken string, jobId int, result JobResult) error {
	_, _, err := postJob(fmt.Sprintf("%s/jobs/%d/result", apiBaseUri, jobId), accessToken, result)
	return err
}
