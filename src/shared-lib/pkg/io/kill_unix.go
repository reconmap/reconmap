//go:build unix

package io

import (
	"os/exec"
	"syscall"
)

// killGroupOnCancel makes cancelling the command also stop the processes it started, which would
// otherwise keep running (e.g. a tool started by a shell script).
func killGroupOnCancel(cmd *exec.Cmd) {
	cmd.SysProcAttr = &syscall.SysProcAttr{Setpgid: true}
	cmd.Cancel = func() error {
		return syscall.Kill(-cmd.Process.Pid, syscall.SIGKILL)
	}
}
