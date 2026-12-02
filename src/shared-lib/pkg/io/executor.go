package io

import (
	"os"
	"os/exec"
	"sync"
)

// ExecOptions changes how a command is run.
type ExecOptions struct {
	// Dir is the working directory; empty means the current one.
	Dir string
	// Env is appended to the runner's own environment.
	Env []string
}

type Executor interface {
	Execute(name string, args ...string) (stdout []byte, stderr []byte, err error)
	ExecuteWith(opts ExecOptions, name string, args ...string) (stdout []byte, stderr []byte, err error)
}

type DefaultExecutor struct{}

func (e *DefaultExecutor) Execute(name string, args ...string) ([]byte, []byte, error) {
	return e.ExecuteWith(ExecOptions{}, name, args...)
}

func (e *DefaultExecutor) ExecuteWith(opts ExecOptions, name string, args ...string) ([]byte, []byte, error) {
	cmd := exec.Command(name, args...)
	cmd.Dir = opts.Dir
	if len(opts.Env) > 0 {
		cmd.Env = append(os.Environ(), opts.Env...)
	}

	var stdout, stderr []byte
	var errStdout, errStderr error
	stdoutIn, _ := cmd.StdoutPipe()
	stderrIn, _ := cmd.StderrPipe()
	err := cmd.Start()
	if err != nil {
		return nil, nil, err
	}
	var wg sync.WaitGroup
	wg.Go(func() {
		stdout, errStdout = CopyAndCapture(os.Stdout, stdoutIn)
	})

	stderr, errStderr = CopyAndCapture(os.Stderr, stderrIn)

	wg.Wait()

	err = cmd.Wait()
	if errStdout != nil {
		return stdout, stderr, errStdout
	}
	if errStderr != nil {
		return stdout, stderr, errStderr
	}
	return stdout, stderr, err
}
