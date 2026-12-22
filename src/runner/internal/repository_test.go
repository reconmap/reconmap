package internal

import (
	"fmt"
	"os"
	"os/exec"
	"path/filepath"
	"strings"
	"testing"

	"github.com/reconmap/shared-lib/pkg/api"
	sharedio "github.com/reconmap/shared-lib/pkg/io"
	"github.com/reconmap/shared-lib/pkg/models"
)

func requireGit(t *testing.T) {
	t.Helper()
	if _, err := exec.LookPath("git"); err != nil {
		t.Skip("git is not installed")
	}
}

// gitEnv isolates test git commands from the developer's own configuration.
func gitEnv(t *testing.T) []string {
	home := t.TempDir()
	return append(os.Environ(),
		"HOME="+home, "XDG_CONFIG_HOME="+home, "GIT_CONFIG_NOSYSTEM=1",
		"GIT_AUTHOR_NAME=t", "GIT_AUTHOR_EMAIL=t@example.com",
		"GIT_COMMITTER_NAME=t", "GIT_COMMITTER_EMAIL=t@example.com")
}

func runGit(t *testing.T, env []string, dir string, stdin string, args ...string) string {
	t.Helper()
	cmd := exec.Command("git", args...)
	cmd.Dir = dir
	cmd.Env = env
	cmd.Stdin = strings.NewReader(stdin)
	out, err := cmd.CombinedOutput()
	if err != nil {
		t.Fatalf("git %v: %v\n%s", args, err, out)
	}
	return strings.TrimSpace(string(out))
}

func TestGitCloneCommandKeepsTokenOutOfArguments(t *testing.T) {
	args, env, err := gitCloneCommand(&models.RepositoryCloneCredentials{
		Url: "https://github.com/acme/app.git", Branch: "main", AuthType: "token", Token: "s3cr3t",
	}, "/tmp/x")
	if err != nil {
		t.Fatal(err)
	}

	want := "clone --depth 1 --single-branch --no-tags --branch main -- https://github.com/acme/app.git /tmp/x"
	if got := strings.Join(args, " "); got != want {
		t.Errorf("args = %q, want %q", got, want)
	}
	for _, a := range args {
		if strings.Contains(a, "s3cr3t") {
			t.Fatalf("token leaked into argv: %v", args)
		}
	}
	joined := strings.Join(env, "\n")
	for _, expected := range []string{"GIT_TERMINAL_PROMPT=0", gitHostEnv + "=github.com", gitUsernameEnv + "=" + defaultTokenUsername, gitTokenEnv + "=s3cr3t"} {
		if !strings.Contains(joined, expected) {
			t.Errorf("env is missing %q", expected)
		}
	}
}

func TestGitCloneCommandWithoutTokenAddsNoCredentialHelper(t *testing.T) {
	for _, authType := range []string{"none", "runner"} {
		_, env, err := gitCloneCommand(&models.RepositoryCloneCredentials{Url: "git@github.com:acme/app.git", AuthType: authType}, "/tmp/x")
		if err != nil {
			t.Fatal(err)
		}
		if strings.Contains(strings.Join(env, "\n"), "credential.helper") {
			t.Errorf("%s: unexpected credential helper in %v", authType, env)
		}
	}
}

func TestGitCloneCommandRejectsTokenOverSsh(t *testing.T) {
	if _, _, err := gitCloneCommand(&models.RepositoryCloneCredentials{Url: "git@github.com:acme/app.git", AuthType: "token", Token: "x"}, "/tmp/x"); err == nil {
		t.Error("expected an error for token auth over ssh")
	}
	if _, _, err := gitCloneCommand(&models.RepositoryCloneCredentials{Url: "https://github.com/acme/app.git", AuthType: "token"}, "/tmp/x"); err == nil {
		t.Error("expected an error for token auth without a token")
	}
}

func TestCredentialHelperOnlyAnswersForTheRepositoryHost(t *testing.T) {
	requireGit(t)
	_, cloneEnv, err := gitCloneCommand(&models.RepositoryCloneCredentials{
		Url: "https://git.example.com/acme/app.git", AuthType: "token", Username: "bot", Token: "s3cr3t",
	}, "/tmp/x")
	if err != nil {
		t.Fatal(err)
	}
	env := append(gitEnv(t), cloneEnv...)

	out := runGit(t, env, t.TempDir(), "protocol=https\nhost=git.example.com\n\n", "credential", "fill")
	if !strings.Contains(out, "username=bot") || !strings.Contains(out, "password=s3cr3t") {
		t.Errorf("expected credentials for the repository host, got %q", out)
	}

	cmd := exec.Command("git", "credential", "fill")
	cmd.Env = env
	cmd.Stdin = strings.NewReader("protocol=https\nhost=evil.example.net\n\n")
	other, _ := cmd.CombinedOutput()
	if strings.Contains(string(other), "s3cr3t") {
		t.Errorf("token was offered to another host: %q", other)
	}
}

func TestRunScheduleClonesRepositoryAndRunsCommandInsideIt(t *testing.T) {
	requireGit(t)
	env := gitEnv(t)
	for _, kv := range env {
		k, v, _ := strings.Cut(kv, "=")
		t.Setenv(k, v)
	}

	source := t.TempDir()
	runGit(t, env, source, "", "init", "-q", "-b", "main")
	if err := os.WriteFile(filepath.Join(source, "app.py"), []byte("print('hi')\n"), 0o644); err != nil {
		t.Fatal(err)
	}
	runGit(t, env, source, "", "add", ".")
	runGit(t, env, source, "", "commit", "-q", "-m", "init")
	head := runGit(t, env, source, "", "rev-parse", "HEAD")

	newApp := NewApp()
	app := &newApp
	app.accessToken = func() (string, error) { return "token", nil }
	app.Executor = &sharedio.DefaultExecutor{}

	var statuses []api.ScanTaskStatus
	var uploads []api.CommandOutput
	app.reportTaskStatus = func(_, _ string, _ int, status api.ScanTaskStatus) error {
		statuses = append(statuses, status)
		return nil
	}
	app.getUsage = func(_, _, id string) (*models.CommandUsage, error) {
		return &models.CommandUsage{ID: id, OutputCapturingMode: "file", OutputFilename: "results.sarif"}, nil
	}
	app.uploadOutput = func(_, _ string, output api.CommandOutput) error {
		uploads = append(uploads, output)
		return nil
	}
	app.getCloneCredentials = func(_, _, repositoryId string) (*models.RepositoryCloneCredentials, error) {
		if repositoryId != "repo-1" {
			return nil, fmt.Errorf("unexpected repository %s", repositoryId)
		}
		return &models.RepositoryCloneCredentials{Url: source, AuthType: "none"}, nil
	}
	server := newDeleteServer(t)

	// The "tool" lists the checkout into its report file, proving it ran inside the clone.
	app.runSchedule(models.CommandSchedule{
		ID: 9, CommandId: "fake", CommandUsageId: "fake-sarif", ProjectId: "p1", ScanRunTaskId: 50,
		CronExpression: "once", RepositoryId: "repo-1",
		ArgumentValues: `sh -c "pwd > results.sarif; ls >> results.sarif"`,
	}, server.URL)

	if len(statuses) != 2 || statuses[1].Status != api.ScanTaskSucceeded {
		t.Fatalf("unexpected statuses: %+v", statuses)
	}
	if statuses[1].CommitSha != head {
		t.Errorf("reported commit %q, want %q", statuses[1].CommitSha, head)
	}
	if len(uploads) != 1 {
		t.Fatalf("expected one upload, got %d", len(uploads))
	}
	upload := uploads[0]
	if upload.RepositoryId != "repo-1" || upload.CommitSha != head || upload.ProjectId != "p1" {
		t.Errorf("unexpected upload metadata: %+v", upload)
	}
	if !strings.Contains(string(upload.Content), "app.py") {
		t.Errorf("command did not run inside the clone; output: %q", upload.Content)
	}

	cloneDir, _, _ := strings.Cut(string(upload.Content), "\n")
	if !strings.Contains(cloneDir, "reconmap-repo-") {
		t.Fatalf("unexpected working directory %q", cloneDir)
	}
	if _, err := os.Stat(cloneDir); !os.IsNotExist(err) {
		t.Errorf("clone directory %s was not removed", cloneDir)
	}
}

func TestRunScheduleFailsWhenCloneFails(t *testing.T) {
	requireGit(t)
	env := gitEnv(t)
	for _, kv := range env {
		k, v, _ := strings.Cut(kv, "=")
		t.Setenv(k, v)
	}

	rec := &scanTestRecorder{}
	app := newScanTestApp(t, rec, nil)
	app.Executor = &sharedio.DefaultExecutor{}
	app.getCloneCredentials = func(_, _, _ string) (*models.RepositoryCloneCredentials, error) {
		return &models.RepositoryCloneCredentials{Url: filepath.Join(t.TempDir(), "missing"), AuthType: "none"}, nil
	}
	server := newDeleteServer(t)

	app.runSchedule(models.CommandSchedule{
		ID: 10, CommandId: "fake", CommandUsageId: "fake", ProjectId: "p1", ScanRunTaskId: 51,
		CronExpression: "once", RepositoryId: "repo-1", ArgumentValues: "true",
	}, server.URL)

	if len(rec.statuses) != 2 || !strings.HasPrefix(rec.statuses[1], "51:failed:git clone failed") {
		t.Errorf("unexpected statuses: %v", rec.statuses)
	}
	if len(rec.uploads) != 0 {
		t.Errorf("nothing should be uploaded, got %v", rec.uploads)
	}
}
