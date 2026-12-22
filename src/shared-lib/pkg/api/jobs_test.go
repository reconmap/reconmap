package api

import (
	"errors"
	"io"
	"net/http"
	"net/http/httptest"
	"testing"
)

func TestJobRequests(t *testing.T) {
	status, response := http.StatusOK, `{"id": 7, "commandLine": "nmap x", "projectId": null, "scanRunTaskId": null, "leaseSeconds": 300}`
	var request string
	server := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		body, _ := io.ReadAll(r.Body)
		request = r.Method + " " + r.URL.Path + " " + r.Header.Get("Authorization") + " " + string(body)
		w.WriteHeader(status)
		io.WriteString(w, response)
	}))
	defer server.Close()

	job, err := ClaimJob(server.URL, "token")
	if err != nil || job == nil || job.ID != 7 || job.CommandLine != "nmap x" || job.LeaseSeconds != 300 {
		t.Fatalf("unexpected job %+v, %v", job, err)
	}
	if request != "POST /jobs/claim Bearer token " {
		t.Errorf("unexpected request %q", request)
	}

	status, response = http.StatusNoContent, ""
	if job, err := ClaimJob(server.URL, "token"); job != nil || err != nil {
		t.Errorf("expected no job, got %+v, %v", job, err)
	}
	if err := ReportJobResult(server.URL, "token", 7, JobResult{Status: JobFailed, Error: "boom"}); err != nil {
		t.Error(err)
	}
	if request != `POST /jobs/7/result Bearer token {"status":"failed","error":"boom"}` {
		t.Errorf("unexpected request %q", request)
	}

	status = http.StatusConflict
	if err := RenewJobLease(server.URL, "token", 7); !errors.Is(err, ErrJobLost) {
		t.Errorf("expected ErrJobLost, got %v", err)
	}
	status = http.StatusBadGateway
	if err := RenewJobLease(server.URL, "token", 7); err == nil || errors.Is(err, ErrJobLost) {
		t.Errorf("an API failure must not look like a lost job, got %v", err)
	}
}
