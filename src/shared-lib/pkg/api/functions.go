package api

import (
	"encoding/json"
	"errors"
	"io"
	"net/http"

	"github.com/reconmap/shared-lib/pkg/models"
)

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
