package internal

import (
	"context"
	"fmt"
	"os"
	"strings"

	sharedio "github.com/reconmap/shared-lib/pkg/io"
	"github.com/reconmap/shared-lib/pkg/models"
)

// Environment variables the inline credential helper reads. They are set on the git process only,
// so the token never appears in argv, the remote URL, .git/config or the logs.
const (
	gitHostEnv     = "RECONMAP_GIT_HOST"
	gitUsernameEnv = "RECONMAP_GIT_USERNAME"
	gitTokenEnv    = "RECONMAP_GIT_TOKEN"

	defaultTokenUsername = "x-access-token"
)

// gitCredentialHelper answers git's "get" requests for the expected host only, so a redirect to
// another host never receives the token.
const gitCredentialHelper = `!f() { test "$1" = get || exit 0; h=; while IFS= read -r l && [ -n "$l" ]; do case "$l" in host=*) h="${l#host=}";; esac; done; [ "$h" = "$` + gitHostEnv + `" ] || exit 0; printf 'username=%s\npassword=%s\n' "$` + gitUsernameEnv + `" "$` + gitTokenEnv + `"; }; f`

// clonedRepository is a fresh checkout that a command runs in.
type clonedRepository struct {
	Dir       string
	CommitSha string
}

// gitCloneCommand builds the argv and extra environment for a shallow clone of creds.Url into dir.
func gitCloneCommand(creds *models.RepositoryCloneCredentials, dir string) ([]string, []string, error) {
	args := []string{"clone", "--depth", "1", "--single-branch", "--no-tags"}
	if creds.Branch != "" {
		args = append(args, "--branch", creds.Branch)
	}
	args = append(args, "--", creds.Url, dir)

	env := []string{"GIT_TERMINAL_PROMPT=0"}
	if os.Getenv("GIT_SSH_COMMAND") == "" {
		// Never wait for a passphrase or host-key prompt on an unattended runner.
		env = append(env, "GIT_SSH_COMMAND=ssh -o BatchMode=yes")
	}

	if creds.AuthType == "token" {
		if creds.Token == "" {
			return nil, nil, fmt.Errorf("the repository uses token authentication but no token was provided")
		}
		host, err := httpsHost(creds.Url)
		if err != nil {
			return nil, nil, err
		}
		username := creds.Username
		if username == "" {
			username = defaultTokenUsername
		}
		env = append(env,
			// The empty helper resets any helpers from the host's git config before ours is added.
			"GIT_CONFIG_COUNT=2",
			"GIT_CONFIG_KEY_0=credential.helper", "GIT_CONFIG_VALUE_0=",
			"GIT_CONFIG_KEY_1=credential.helper", "GIT_CONFIG_VALUE_1="+gitCredentialHelper,
			gitHostEnv+"="+host,
			gitUsernameEnv+"="+username,
			gitTokenEnv+"="+creds.Token,
		)
	}

	return args, env, nil
}

// httpsHost returns the host[:port] of an https URL, as git reports it to credential helpers.
func httpsHost(rawUrl string) (string, error) {
	rest, ok := strings.CutPrefix(rawUrl, "https://")
	if !ok {
		return "", fmt.Errorf("token authentication requires an https:// repository URL")
	}
	host, _, _ := strings.Cut(rest, "/")
	if host == "" || strings.Contains(host, "@") {
		return "", fmt.Errorf("invalid repository URL")
	}
	return host, nil
}

// cloneRepository checks out the job's repository into a new temporary directory.
// The caller must remove Dir when done, even on error.
func (app *App) cloneRepository(ctx context.Context, restApiUrl string, repositoryId string) (*clonedRepository, error) {
	accessToken, err := app.accessToken()
	if err != nil {
		return nil, err
	}
	creds, err := app.getCloneCredentials(restApiUrl, accessToken, repositoryId)
	if err != nil {
		return nil, fmt.Errorf("unable to get clone credentials for repository %s: %w", repositoryId, err)
	}

	dir, err := os.MkdirTemp("", "reconmap-repo-*")
	if err != nil {
		return nil, fmt.Errorf("unable to create a directory for the clone: %w", err)
	}
	repo := &clonedRepository{Dir: dir}

	args, env, err := gitCloneCommand(creds, dir)
	if err != nil {
		return repo, err
	}

	app.Logger.Infof("cloning repository %s", creds.Url)
	if _, stderr, err := app.Executor.ExecuteWith(ctx, sharedio.ExecOptions{Env: env}, "git", args...); err != nil {
		return repo, fmt.Errorf("git clone failed: %v%s", err, lastLine(stderr))
	}

	stdout, _, err := app.Executor.ExecuteWith(ctx, sharedio.ExecOptions{Dir: dir}, "git", "rev-parse", "HEAD")
	if err != nil {
		return repo, fmt.Errorf("unable to read the cloned commit: %w", err)
	}
	repo.CommitSha = strings.TrimSpace(string(stdout))

	return repo, nil
}

// lastLine returns the last non-empty line of a command's stderr, for error messages.
func lastLine(output []byte) string {
	lines := strings.Split(strings.TrimSpace(string(output)), "\n")
	last := strings.TrimSpace(lines[len(lines)-1])
	if last == "" {
		return ""
	}
	if len(last) > 300 {
		last = last[:300]
	}
	return ": " + last
}
