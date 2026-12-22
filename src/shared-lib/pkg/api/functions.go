package api

import (
	"bytes"
	"encoding/json"
	"errors"
	"io"
	"net/http"

	"github.com/reconmap/shared-lib/pkg/models"
)

func RunnerBoot(apiBaseUri string, clientId string, accessToken string, systemInfo *SystemInfo) (*models.CommandSchedules, error) {
	var apiUrl string = apiBaseUri + "/runners/" + clientId + "/boot"
	marshalled, err := json.Marshal(systemInfo)

	client := DefaultHTTPClient
	req, err := http.NewRequest("PATCH", apiUrl, bytes.NewBuffer(marshalled))
	if err != nil {
		return nil, err
	}
	req.Header.Add("Authorization", "Bearer "+accessToken)
	req.Header.Add("Content-Type", "application/json")

	response, err := client.Do(req)
	if err != nil {
		return nil, err
	}

	defer response.Body.Close()

	if response.StatusCode < 200 || response.StatusCode >= 300 {
		return nil, errors.New("unexpected status code from API: " + response.Status)
	}

	_, err = io.ReadAll(response.Body)
	if err != nil {
		return nil, err
	}

	return nil, nil
}

func RunnerPing(apiBaseUri string, clientId string, accessToken string) (*models.CommandSchedules, error) {
	var apiUrl string = apiBaseUri + "/runners/" + clientId + "/ping"

	client := DefaultHTTPClient
	req, err := http.NewRequest("PATCH", apiUrl, nil)
	if err != nil {
		return nil, err
	}
	req.Header.Add("Authorization", "Bearer "+accessToken)

	response, err := client.Do(req)
	if err != nil {
		return nil, err
	}

	defer response.Body.Close()

	if response.StatusCode < 200 || response.StatusCode >= 300 {
		return nil, errors.New("unexpected status code from API: " + response.Status)
	}

	_, err = io.ReadAll(response.Body)
	if err != nil {
		return nil, err
	}

	return nil, nil
}

func GetCommandsSchedules(apiBaseUri string, accessToken string) (*models.CommandSchedules, error) {
	var apiUrl string = apiBaseUri + "/commands/schedules"

	client := DefaultHTTPClient
	req, err := http.NewRequest("GET", apiUrl, nil)
	if err != nil {
		return nil, err
	}
	req.Header.Add("Authorization", "Bearer "+accessToken)

	response, err := client.Do(req)
	if err != nil {
		return nil, err
	}

	defer response.Body.Close()

	if response.StatusCode < 200 || response.StatusCode >= 300 {
		return nil, errors.New("unexpected status code from API: " + response.Status)
	}

	body, err := io.ReadAll(response.Body)
	if err != nil {
		return nil, err
	}

	var schedules *models.CommandSchedules = &models.CommandSchedules{}

	if err = json.Unmarshal(body, schedules); err != nil {
		return nil, err
	}

	return schedules, nil
}

func GetCommandUsageById(apiBaseUri string, accessToken string, id string) (*models.CommandUsage, error) {
	var apiUrl string = apiBaseUri + "/commands/0/usages/" + id

	client := DefaultHTTPClient
	req, err := NewRmapRequest("GET", apiUrl, nil)
	if err != nil {
		return nil, err
	}
	req.Header.Add("Content-Type", "application/json")
	req.Header.Add("Authorization", "Bearer "+accessToken)

	response, err := client.Do(req)
	if err != nil {
		return nil, err
	}

	defer response.Body.Close()
	body, err := io.ReadAll(response.Body)

	if response.StatusCode != http.StatusOK {
		return nil, errors.New("error from server: " + string(response.Status))
	}

	if err != nil {
		return nil, errors.New("unable to read response from server")
	}

	var command *models.CommandUsage = &models.CommandUsage{}

	if err = json.Unmarshal([]byte(body), command); err != nil {
		return command, err
	}

	return command, nil
}

