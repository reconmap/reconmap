//go:build !unix

package io

import "os/exec"

// killGroupOnCancel does nothing here: cancelling only stops the command itself.
func killGroupOnCancel(*exec.Cmd) {}
