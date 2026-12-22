package internal

import (
	"context"
	"net/http"
	"os"
	"os/signal"
	"reconmap/runner/internal/build"
	"reconmap/runner/internal/configuration"
	"runtime"
	"strings"
	"syscall"
	"time"
	"unicode"

	"fmt"
	"log"
	"net"

	"github.com/gorilla/mux"
	"github.com/reconmap/shared-lib/pkg/api"
	sharedconfig "github.com/reconmap/shared-lib/pkg/configuration"
	sharedio "github.com/reconmap/shared-lib/pkg/io"
	"github.com/reconmap/shared-lib/pkg/logging"
	"github.com/reconmap/shared-lib/pkg/models"
	"github.com/shirou/gopsutil/v4/cpu"
	"github.com/shirou/gopsutil/v4/mem"
	"go.uber.org/zap"
)

// App contains the runner's dependencies and state.
type App struct {
	muxRouter           *mux.Router
	Logger              *zap.SugaredLogger
	Executor            sharedio.Executor
	pollInterval        time.Duration
	reportRetryInterval time.Duration

	// accessToken returns a valid token for the API; call it before each request.
	accessToken func() (string, error)

	// API calls made while running jobs; replaceable in tests.
	claimJob            func(apiBaseUri, accessToken string) (*models.Job, error)
	renewJobLease       func(apiBaseUri, accessToken string, jobId int) error
	reportJobResult     func(apiBaseUri, accessToken string, jobId int, result api.JobResult) error
	getUsage            func(apiBaseUri, accessToken, usageId string) (*models.CommandUsage, error)
	uploadOutput        func(apiBaseUri, accessToken string, output api.CommandOutput) error
	getCloneCredentials func(apiBaseUri, accessToken, repositoryId string) (*models.RepositoryCloneCredentials, error)
}

var logger = logging.GetLoggerInstance()

// NewApp returns an App with its HTTP router and API clients initialised.
func NewApp() App {
	muxRouter := mux.NewRouter()
	muxRouter.HandleFunc("/term", handleWebsocket)

	return App{
		muxRouter:           muxRouter,
		Logger:              logging.GetLoggerInstance(),
		Executor:            &sharedio.DefaultExecutor{},
		accessToken:         newTokenSource(fetchAccessToken).Token,
		pollInterval:        10 * time.Second,
		reportRetryInterval: 5 * time.Second,
		claimJob:            api.ClaimJob,
		renewJobLease:       api.RenewJobLease,
		reportJobResult:     api.ReportJobResult,
		getUsage:            api.GetCommandUsageById,
		uploadOutput:        api.UploadCommandOutput,
		getCloneCredentials: api.GetRepositoryCloneCredentials,
	}
}

func GetLocalIP() net.IP {
	conn, err := net.Dial("udp", "8.8.8.8:80")
	if err != nil {
		log.Fatal(err)
	}
	defer conn.Close()

	localAddress := conn.LocalAddr().(*net.UDPAddr)

	return localAddress.IP
}

func (app *App) getSystemInfo(listenAddress string) api.SystemInfo {
	hostname, err := os.Hostname()
	if err != nil {
		hostname = "unknown"
	}
	cpuInfo, err := cpu.Counts(true)
	cpuStr := "unknown"

	if err == nil {
		cpuStr = fmt.Sprintf("%d cores", cpuInfo)
	}

	vmStat, err := mem.VirtualMemory()
	memStr := "unknown"
	if err == nil {
		memStr = fmt.Sprintf("%.2fGB", float64(vmStat.Total)/(1024*1024*1024))
	}

	return api.SystemInfo{
		Version:       build.BuildVersion,
		Hostname:      hostname,
		Arch:          runtime.GOARCH,
		Os:            runtime.GOOS,
		CPU:           cpuStr,
		Memory:        memStr,
		IpAddress:     GetLocalIP().String(),
		ListenAddress: listenAddress,
	}
}

// splitCommandLine splits a command line into arguments, honouring single and double quotes.
func splitCommandLine(commandLine string) []string {
	var args []string
	var current strings.Builder
	var quote rune
	inArg := false

	for _, r := range commandLine {
		switch {
		case quote != 0:
			if r == quote {
				quote = 0
			} else {
				current.WriteRune(r)
			}
		case r == '"' || r == '\'':
			quote = r
			inArg = true
		case unicode.IsSpace(r):
			if inArg {
				args = append(args, current.String())
				current.Reset()
				inArg = false
			}
		default:
			current.WriteRune(r)
			inArg = true
		}
	}
	if inArg {
		args = append(args, current.String())
	}

	return args
}

// Run starts the runner. It returns when the process is asked to stop, after ending the jobs it was running.
func (app *App) Run(listenAddress string) error {
	app.Logger.Info("Reconmap runner starting...")

	config, err := sharedconfig.ReadConfig[configuration.Config]("config-reconmapd.json")
	if err != nil {
		app.Logger.Error("unable to read reconmapd config", zap.Error(err))
		return err
	}

	accessToken, err := app.accessToken()
	if err != nil {
		return err
	}

	restApiUrl := config.ReconmapApiConfig.BaseUri

	ctx, stop := signal.NotifyContext(context.Background(), os.Interrupt, syscall.SIGTERM)
	defer stop()

	maxConcurrentJobs := config.MaxConcurrentJobs
	if maxConcurrentJobs <= 0 {
		maxConcurrentJobs = defaultMaxConcurrentJobs
	}
	jobsEnded := make(chan struct{})
	go func() {
		defer close(jobsEnded)
		app.processJobs(ctx, restApiUrl, maxConcurrentJobs)
	}()

	ticker := time.NewTicker(1 * time.Minute)
	defer ticker.Stop()

	go func() {
		systemInfo := app.getSystemInfo(listenAddress)
		app.Logger.Info("sending boot event to API")
		_, err := api.RunnerBoot(restApiUrl, config.ClientID, accessToken, &systemInfo)
		if err != nil {
			app.Logger.Error("unable to send boot notification", zap.Error(err))
		}
	}()
	go func() {
		for range ticker.C {
			app.Logger.Info("sending ping event to API")
			accessToken, err := app.accessToken()
			if err != nil {
				app.Logger.Error("unable to send ping notification", zap.Error(err))
				continue
			}
			_, err = api.RunnerPing(restApiUrl, config.ClientID, accessToken)
			if err != nil {
				app.Logger.Error("unable to send ping notification", zap.Error(err))
			}
		}
	}()

	go func() {
		if err := http.ListenAndServe(listenAddress, app.muxRouter); err != nil {
			app.Logger.Fatal("Something went wrong with the webserver", zap.Error(err))
		}
	}()

	<-ctx.Done()
	stop() // A second signal ends the process at once.
	app.Logger.Info("Reconmap runner stopping...")
	<-jobsEnded

	return nil
}
