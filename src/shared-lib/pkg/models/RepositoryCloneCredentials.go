package models

// RepositoryCloneCredentials is what the API hands a runner right before it clones a project repository.
type RepositoryCloneCredentials struct {
	Url      string `json:"url"`
	Branch   string `json:"branch"`
	AuthType string `json:"authType"`
	Username string `json:"username"`
	Token    string `json:"token"`
}
