---
title: Runners
---

Runners are the machines where Reconmap executes commands. You can see and manage them by navigating to **Settings > Runners** in the dashboard.

## Runners list

![Runners list](../../images/screenshots/runners.png)

The list shows every registered runner with its status (**Online** if it pinged the API in the last 5 minutes, **Offline** otherwise), its name, hostname, operating system, architecture, CPU, memory, IP address, listen address, and the last boot and ping times. **Current jobs** names the commands each runner is running now.

Below the list, **Jobs** shows what is running and queued on every runner, followed by the most recent finished jobs. See [Jobs](#jobs).

Use the **Refresh** button to reload the list on demand, without reloading the page.

## Adding a runner

![New runner dialog](../../images/screenshots/runner-create.png)

Click **New runner** on the list page to open the **New runner** dialog. Enter a name, the hostname, and the listen address, then click **Save**.

When the runner is created, its client ID and client secret are displayed in the dialog. They are only shown once, so copy them before closing it. Use them to configure the runner.

The runner only needs to reach Keycloak and the REST API; it keeps a [WebSocket connection](#connection-to-the-api) open to the API, and does not connect to the database, Redis or the message queue. It logs in with its client ID and secret, and renews its access token automatically before it expires.

## Runner details

![Runner details](../../images/screenshots/runner-details.png)

Click a runner's name to open its details page. It shows every detail the runner has reported:

- ID, client ID and whether the runner is enabled.
- Version, hostname, operating system, architecture, CPU and memory.
- IP address and listen address.
- When the runner last booted and last pinged the API.
- The jobs it is running and has run.

Empty values are shown as `(empty)`, which usually means the runner has not reported that detail yet.

Users with the `administrator` or `superuser` role can also open a terminal on the runner from the details page. See [Runner terminal security](terminal-security.md) before enabling this in production.

## Connection to the API

A runner opens one WebSocket connection to the API, at `/api/runners/channel` under the `reconmapApi.baseUri` of its configuration (`wss://` when that starts with `https://`). It uses it to announce itself, ping, claim jobs, renew their leases and report their results. The messages are [protobuf](../../development/runner-protocol.md). Command output is still uploaded over HTTP.

- If the API is served through a reverse proxy, the proxy must allow WebSocket upgrades on that path. The runner pings every 30 seconds, so the usual 60-second idle timeout is enough.
- The API closes the connection when the access token it was opened with expires, and when it stops. The runner reconnects by itself, waiting between 1 and 30 seconds, and its running commands are not affected.
- Deleting a runner disconnects it.

## Jobs

A *job* is one execution of a command: a tool of a scan, or one occurrence of a scheduled command. Each job shows its status, command line, project, scan, start time, duration and error, and the lists refresh every few seconds.

| Status | Meaning |
|---|---|
| Queued | Waiting for a runner. **Cancel** removes it from the queue. |
| Running | Claimed by a runner. A running job cannot be cancelled. |
| Succeeded | The command finished and its output was uploaded. |
| Failed | The command failed, or its runner stopped responding. **Retry** queues it again as a new job. |
| Cancelled | Cancelled before it started. |

Each job is given to exactly one runner, so you can add runners to run more jobs at once. A runner holds a job through a 5-minute lease, which it renews every minute:

- If a runner stops responding, its jobs fail with *The runner stopped responding while running this job* when their leases expire. Reconmap never repeats them by itself, because that would scan the target again: use **Retry** when you are ready.
- If a runner cannot reach the API for 5 minutes, it kills the commands it is running, so a retried job never runs twice at the same time. Keep this in mind when you stop the API for maintenance.
- A runner that is stopped normally ends its commands and reports their jobs as failed.

Retrying a tool of a scan reopens the scan: when the tool finishes, the results are aggregated and a new report is generated. Reports generated before are kept.

A runner runs up to 5 jobs at the same time. Change it with `maxConcurrentJobs` in the runner's configuration, or the `RMAP_MAX_CONCURRENT_JOBS` environment variable.

### Scheduled commands

![Scheduled scans](../../images/screenshots/scan-schedules.png)

The API queues a job each time a schedule is due. Cron expressions have five fields (or a macro such as `@daily`) and are in UTC. An occurrence is skipped if the schedule's previous job has not finished, or if the API was not running at that time. If no runner is available the job stays queued, and starts when a runner is back: cancel it if that would be outside your testing window.

### Who can see jobs

Administrators and superusers see every job. Through `GET /api/jobs`, which accepts `runnerId`, `status` and `limit`, other users only get the jobs of the projects they are members of.

### Running scans

The API tells connected runners as soon as a job is queued, and a runner with a free slot claims it. Runners also ask for queued jobs when they connect, when they finish one, and every minute in case a signal was lost (the signal travels through Redis). For scans started from **Run scan**, a runner executes the stored command line, uploads the command output (standard output, or the usage's output file from the runner's working directory) to Reconmap so it is parsed into the scan's project, and then reports the job as succeeded or failed. The upload carries the scan task id (`scanRunTaskId`), so the scan page can track the parse of that tool's output. The runner needs the scanning tools installed and on its `PATH`. The [command catalog](../../user-guide/scans/command-catalog.md#tools-in-the-catalog) lists every tool a scan may ask for (for example `nmap`, `nuclei`, `testssl`, `semgrep`), along with the SecLists wordlists in `/usr/share/seclists`. A missing tool shows up as a failed task with the error. A tool that exits with a non-zero code also fails its task and uploads nothing, which is why catalog examples pass flags such as `--exit-zero` or `--soft-fail`. Tools that write to a file use a fixed name in the working directory, so avoid running two scans that use the same file name at the same time.

For [code repository](../../user-guide/projects/repositories.md) scans, the runner first makes a shallow clone of the repository into a new temporary directory, runs the tool inside it, uploads the report together with the scanned commit, and deletes the clone. Each tool gets its own clone, so code scans don't share output files. This needs `git` on the runner.
