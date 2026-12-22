//go:build unix

package io

import (
	"context"
	"testing"
	"time"
)

func TestCancellingStopsTheCommandAndItsChildren(t *testing.T) {
	ctx, cancel := context.WithTimeout(t.Context(), 100*time.Millisecond)
	defer cancel()

	start := time.Now()
	// The child keeps the output open, so this only returns early if the child is stopped too.
	_, _, err := (&DefaultExecutor{}).ExecuteWith(ctx, ExecOptions{}, "sh", "-c", "sleep 20 & wait")
	if err == nil {
		t.Error("expected an error from a cancelled command")
	}
	if elapsed := time.Since(start); elapsed > 5*time.Second {
		t.Errorf("the command outlived its cancellation by %s", elapsed)
	}
}
