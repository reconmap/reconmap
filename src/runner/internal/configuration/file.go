package configuration

import "os"

type KeycloakConfig struct {
	BaseUri      string `json:"baseUri"`
	ClientID     string `json:"clientId"`
	ClientSecret string `json:"clientSecret"`
}

type ReconmapApiConfig struct {
	BaseUri string `json:"baseUri"`
}

type Config struct {
	KeycloakConfig    `json:"keycloak"`
	ReconmapApiConfig `json:"reconmapApi"`
	ValidOrigins      string `json:"validOrigins"`
	RunnerDirectory   string `json:"runnerDirectory"`
	// MaxConcurrentJobs limits how many jobs run at once; 0 uses the default.
	MaxConcurrentJobs int `json:"maxConcurrentJobs"`
}

const ConfigFileName string = "config-reconmapd.json"

func NewConfig() Config {
	homeDir, _ := os.UserHomeDir()

	return Config{
		KeycloakConfig: KeycloakConfig{
			BaseUri:      "http://localhost:8080",
			ClientID:     "reconmapd-client",
			ClientSecret: "REPLACE THIS WITH YOUR CLIENT SECRET",
		},
		ReconmapApiConfig: ReconmapApiConfig{
			BaseUri: "http://localhost:5510/api",
		},
		ValidOrigins:      "http://localhost:5500",
		RunnerDirectory:   homeDir,
		MaxConcurrentJobs: 5,
	}
}
