package api

import (
	"bytes"
	"encoding/json"
	"fmt"
	"io"
	"mime/multipart"
	"net/http"
	"net/url"
	"strconv"

	"github.com/reconmap/shared-lib/pkg/models"
)

const (
	ScanTaskRunning   = "running"
	ScanTaskSucceeded = "succeeded"
	ScanTaskFailed    = "failed"
)

type scanTaskStatusRequest struct {
	Status    string `json:"status"`
	Error     string `json:"error,omitempty"`
	CommitSha string `json:"commitSha,omitempty"`
}

// ScanTaskStatus is a progress report for a scan task.
type ScanTaskStatus struct {
	Status string
	// Error is only sent for failed tasks.
	Error string
	// CommitSha is the commit a repository scan ran against, if any.
	CommitSha string
}

// CommandOutput is the result of a command run, to be parsed into a project.
type CommandOutput struct {
	CommandUsageId string
	ProjectId      string
	// RepositoryId and CommitSha are set for commands run against a project repository.
	RepositoryId string
	CommitSha    string
	// ScanRunTaskId is set for outputs of scan run tasks, so the API tracks their parsing.
	ScanRunTaskId int
	FileName      string
	Content       []byte
}

func doAuthorised(req *http.Request, accessToken string) error {
	req.Header.Add("Authorization", "Bearer "+accessToken)

	response, err := DefaultHTTPClient.Do(req)
	if err != nil {
		return err
	}
	defer response.Body.Close()

	if response.StatusCode < 200 || response.StatusCode >= 300 {
		body, _ := io.ReadAll(response.Body)
		return fmt.Errorf("unexpected status code from API: %s %s", response.Status, string(body))
	}

	return nil
}

// ReportScanTaskStatus tells the API how a scan task is progressing.
func ReportScanTaskStatus(apiBaseUri string, accessToken string, taskId int, status ScanTaskStatus) error {
	payload, err := json.Marshal(scanTaskStatusRequest{Status: status.Status, Error: status.Error, CommitSha: status.CommitSha})
	if err != nil {
		return err
	}

	req, err := http.NewRequest("POST", fmt.Sprintf("%s/scans/tasks/%d/status", apiBaseUri, taskId), bytes.NewReader(payload))
	if err != nil {
		return err
	}
	req.Header.Add("Content-Type", "application/json")

	return doAuthorised(req, accessToken)
}

// UploadCommandOutput sends the output of a command to the API so it is parsed into the project.
func UploadCommandOutput(apiBaseUri string, accessToken string, output CommandOutput) error {
	var body bytes.Buffer
	writer := multipart.NewWriter(&body)

	fields := [][2]string{
		{"commandUsageId", output.CommandUsageId},
		{"projectId", output.ProjectId},
		{"repositoryId", output.RepositoryId},
		{"commitSha", output.CommitSha},
	}
	if output.ScanRunTaskId != 0 {
		fields = append(fields, [2]string{"scanRunTaskId", strconv.Itoa(output.ScanRunTaskId)})
	}
	for _, field := range fields {
		if field[1] == "" {
			continue
		}
		if err := writer.WriteField(field[0], field[1]); err != nil {
			return err
		}
	}
	part, err := writer.CreateFormFile("resultFile", output.FileName)
	if err != nil {
		return err
	}
	if _, err = part.Write(output.Content); err != nil {
		return err
	}
	if err = writer.Close(); err != nil {
		return err
	}

	req, err := http.NewRequest("POST", apiBaseUri+"/commands/outputs", &body)
	if err != nil {
		return err
	}
	req.Header.Add("Content-Type", writer.FormDataContentType())

	return doAuthorised(req, accessToken)
}

// GetRepositoryCloneCredentials fetches what is needed to clone a project repository.
// The API only answers while a schedule for that repository is pending.
func GetRepositoryCloneCredentials(apiBaseUri string, accessToken string, repositoryId string) (*models.RepositoryCloneCredentials, error) {
	req, err := http.NewRequest("GET", fmt.Sprintf("%s/repositories/%s/clone-credentials", apiBaseUri, url.PathEscape(repositoryId)), nil)
	if err != nil {
		return nil, err
	}
	req.Header.Add("Authorization", "Bearer "+accessToken)

	response, err := DefaultHTTPClient.Do(req)
	if err != nil {
		return nil, err
	}
	defer response.Body.Close()

	if response.StatusCode != http.StatusOK {
		return nil, fmt.Errorf("unexpected status code from API: %s", response.Status)
	}

	credentials := &models.RepositoryCloneCredentials{}
	if err := json.NewDecoder(response.Body).Decode(credentials); err != nil {
		return nil, fmt.Errorf("unable to decode clone credentials: %w", err)
	}
	return credentials, nil
}
