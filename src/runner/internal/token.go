package internal

import (
	"fmt"
	"os"
	"sync"
	"time"
)

const (
	// tokenRenewalMargin is how long before its expiry a token is replaced, so that it does not
	// expire while a request is in flight.
	tokenRenewalMargin = time.Minute

	tokenRequestTimeout = 30 * time.Second
)

// tokenSource hands out an access token for the API, replacing it before it expires.
// It is safe for concurrent use.
type tokenSource struct {
	// fetch requests a new token and returns it with its lifetime.
	fetch func() (string, time.Duration, error)
	now   func() time.Time

	mu        sync.Mutex
	token     string
	expiresAt time.Time
}

func newTokenSource(fetch func() (string, time.Duration, error)) *tokenSource {
	return &tokenSource{fetch: fetch, now: time.Now}
}

// Token returns a valid access token. Long-running work must call it before each API request
// instead of keeping the result, because a command can outlive the token it started with.
func (s *tokenSource) Token() (string, error) {
	s.mu.Lock()
	defer s.mu.Unlock()

	requestedAt := s.now()
	if s.token != "" && requestedAt.Before(s.expiresAt.Add(-tokenRenewalMargin)) {
		return s.token, nil
	}

	token, lifetime, err := s.fetch()
	if err != nil {
		if s.token != "" && s.now().Before(s.expiresAt) {
			logger.Warnf("unable to renew the access token, using the current one until it expires: %v", err)
			return s.token, nil
		}
		return "", fmt.Errorf("unable to login to keycloak: %w", err)
	}

	s.token = token
	s.expiresAt = requestedAt.Add(lifetime)
	// Commands started by the runner (such as rmap) read the token from the environment.
	if err := os.Setenv("RMAP_SESSION_TOKEN", token); err != nil {
		logger.Warnf("unable to export the session token: %v", err)
	}

	return token, nil
}
