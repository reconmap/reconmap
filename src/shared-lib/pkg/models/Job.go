package models

// Job is a command the API handed to this runner. The runner holds it through a lease that it must
// renew before LeaseSeconds pass.
type Job struct {
	ID             int    `json:"id"`
	CommandLine    string `json:"commandLine"`
	CommandUsageId string `json:"commandUsageId"`
	ProjectId      string `json:"projectId"`
	RepositoryId   string `json:"repositoryId"`
	ScanRunTaskId  int    `json:"scanRunTaskId"`
	LeaseSeconds   int    `json:"leaseSeconds"`
}
