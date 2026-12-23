package internal

import (
	"context"
	"net/http"
	"os"
	"os/signal"
	"reconmap/runner/internal/build"
	"reconmap/runner/internal/configuration"
	"reconmap/runner/internal/protocol"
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

	channel      *serverChannel
	jobAvailable <-chan struct{}

	// Requests made to the API while running jobs; replaceable in tests. The first three use the channel.
	claimJob            func() (*protocol.Job, error)
	renewJobLease       func(jobId int32) error
	reportJobResult     func(result *protocol.JobResult) error
	getUsage            func(apiBaseUri, accessToken, usageId string) (*models.CommandUsage, error)
	uploadOutput        func(apiBaseUri, accessToken string, output api.CommandOutput) error
	getCloneCredentials func(apiBaseUri, accessToken, repositoryId string) (*models.RepositoryCloneCredentials, error)
}

var logger = logging.GetLoggerInstance()

// NewApp returns an App with its HTTP router and API clients initialised.
func NewApp() App {
	muxRouter := mux.NewRouter()
	muxRouter.HandleFunc("/term", handleWebsocket)

	accessToken := newTokenSource(fetchAccessToken).Token
	channel := newServerChannel(accessToken)

	return App{
		muxRouter:           muxRouter,
		Logger:              logging.GetLoggerInstance(),
		Executor:            &sharedio.DefaultExecutor{},
		accessToken:         accessToken,
		channel:             channel,
		jobAvailable:        channel.jobAvailable,
		pollInterval:        time.Minute,
		reportRetryInterval: 5 * time.Second,
		claimJob:            channel.claimJob,
		renewJobLease:       channel.renewJobLease,
		reportJobResult:     channel.reportJobResult,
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

func (app *App) getSystemInfo(listenAddress string) *protocol.Boot {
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

	return &protocol.Boot{
		Version:    build.BuildVersion,
		Hostname:   hostname,
		Arch:       runtime.GOARCH,
		Os:         runtime.GOOS,
		Cpu:        cpuStr,
		Memory:     memStr,
		Ip:         GetLocalIP().String(),
		ListenAddr: listenAddress,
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

	// Fail now if the credentials are wrong, instead of retrying in the background.
	if _, err := app.accessToken(); err != nil {
		return err
	}

	restApiUrl := config.ReconmapApiConfig.BaseUri
	channelUrl, err := channelURL(restApiUrl)
	if err != nil {
		return err
	}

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

	// The channel outlives ctx, because the jobs that end on shutdown report their results through it.
	channelCtx, closeChannel := context.WithCancel(context.Background())
	defer closeChannel()
	channelClosed := make(chan struct{})
	go func() {
		defer close(channelClosed)
		app.channel.run(channelCtx, channelUrl, app.getSystemInfo(listenAddress))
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
	closeChannel()
	<-channelClosed

	return nil
}
