# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- **Runners stay connected to the API.** `reconmapd` opens a WebSocket to `/api/runners/channel` and uses protobuf messages to announce itself, ping, claim jobs, renew leases and report results. Queued jobs start at once instead of waiting for the runner's next poll. The schemas are in `src/proto`. See [Runner protocol](docs/pages/development/runner-protocol.md).
- **Asset scope.** Assets are *In scope*, *Out of scope* or *Pending review* (the default), with an optional note. Nested assets follow their parent until they get their own scope. Scans do not run against out-of-scope assets: the check is made when a scan starts and again when a runner picks up each command, including retries, recurring schedules and repository scans. Out-of-scope addresses inside a scanned range are excluded with the tool's own flag (the new `excludeArg` field of the command catalog), and tools that cannot exclude them are skipped. The API adds `scope` and `scopeNote` to assets. The database schema adds the `scope` and `scope_note` columns to `asset`; no migration is provided. See [Scope](docs/pages/user-guide/projects/assets.md#scope).
- **See what runners are doing.** The runners page and each runner's page list jobs: what is running, queued and finished, with the command line, project, scan, duration and error. The scan page names the runner of each tool. Failed jobs can be retried and queued jobs cancelled. The same data is available from `GET /api/jobs`, limited to a user's own projects unless they are an administrator or superuser. See [Jobs](docs/pages/administration/runners/index.md#jobs).
- **Several runners can share the work.** Each job is leased to a single runner; before, every runner ran every command. If a runner stops responding, its jobs are marked as failed within minutes instead of appearing to run forever, and are only repeated when someone retries them.
- Runners have a `maxConcurrentJobs` setting (default 5). Before, there was no limit.
- **Clearer REST API reference.** The API docs, now at `/docs` instead of `/swagger`, carry the Reconmap logo and colours, and the OpenAPI document (`/openapi/v1.json`) describes the API instead of only listing routes: an introduction covering authentication with API tokens or Keycloak tokens, endpoints grouped into named and described sections (*Projects*, *Findings*, *API tokens*…) instead of raw controller names, a summary for every operation (*List projects*, *Partially update project*…), unique operation ids for client generators, a bearer security scheme with `401`/`403` responses on protected operations, the API version, license and links. The UI starts collapsed, sorts sections alphabetically, can filter them, keeps the token across reloads and links straight to an operation. See [REST API reference](docs/pages/integrations/rest-api.md).
- **Command catalog in YAML, with about 140 usage examples for 50 tools.** Commands are no longer C# classes: each tool is a file in `src/server/Api/commands/` listing usage examples, each with its arguments, placeholders, target types, objectives, phase, output capture and parser. The catalog goes from 12 examples to 138 and covers network scanning (Nmap, naabu, Masscan, enum4linux-ng, SMBMap, snmp-check), DNS and subdomains (Subfinder, Amass, assetfinder, dnsx, DNSRecon, dig, whois), web discovery and testing (httpx, Katana, gau, waybackurls, WhatWeb, WAFW00F, curl, Nuclei, Nikto, ffuf, Gobuster, feroxbuster, Arjun, sqlmap, Dalfox), TLS (testssl, sslscan, SSLyze), code (Semgrep rulesets, Bandit, Gosec, Brakeman, Flawfinder), secrets (Gitleaks history, detect-secrets), dependencies and SBOMs (Trivy, Grype, OWASP Dependency-Check, cdxgen, pip-audit, npm audit, Snyk) and infrastructure as code (Checkov, KICS, tfsec, Hadolint, Trivy config, Snyk IaC). Tools without a dedicated parser use SARIF, CycloneDX or the AI parser. The API validates the catalog at startup and stops with a clear error if a file is invalid. Operators can add their own tools from extra directories with `Commands:ExtraCatalogPaths`, without rebuilding. `GET /api/commands` and `/api/commands/{id}/usages` also return target types, objectives, phase and the intrusive/default flags. The tools must be installed on the runner host. See [Command catalog](docs/pages/user-guide/scans/command-catalog.md).
- **AI-adapted scan arguments.** When planning a scan, the AI receives the catalog examples that fit the target and objective, picks up to 12, and may adapt their arguments to the target. Adapted arguments are only used if they keep the target, the output flags the parser needs and any required flags, and contain no shell syntax, denied flags (for example reading targets from files) or paths outside a cloned repository. Otherwise the example's own arguments are used. Scan tasks record whether their arguments were adapted, and the scan page marks them **Adapted by AI**. Intrusive examples (sqlmap, Dalfox, Nmap `vuln` scripts, Masscan, Nuclei default logins and DAST, Amass active) are never scheduled by scans. The database schema adds `scan_run_task.arguments_adapted` (no migration is provided; on an existing database run `ALTER TABLE scan_run_task ADD COLUMN arguments_adapted BOOLEAN NOT NULL DEFAULT FALSE;`).
- **Scan workflow graph.** The scan page (`/scans/runs/:id`) now draws a scan as a live workflow graph: one node per tool, one node per tool that parses its output, an **Aggregate** node and a **Report** node, linked by arrows that animate while data flows. Each node shows its status (*Waiting*, *Queued*, *Working*, *Done*, *Failed* or *Skipped*). Parse nodes and the aggregate show how many new assets and findings were added, and the totals are also shown above the graph. These stages are tracked on the server: the runner sends the scan task id with each output upload, the result processor records each parse's status and counts, the counts are totalled once every output has been parsed, and a report is then generated automatically from the oldest report template. `GET /api/scans/{id}` returns `aggregateStatus`, `assetsFound`, `findingsFound`, `reportStatus`, `reportId` and `reportError` on the scan, and `parseStatus`, `parseError`, `assetsFound` and `findingsFound` on each task. Update the runner together with the API: older runners don't send the task id, so their parses show as *Skipped*. The database schema adds these columns to `scan_run` and `scan_run_task`. No migration is provided; on an existing database run:
  ```sql
  ALTER TABLE scan_run ADD COLUMN aggregate_status VARCHAR(20) NOT NULL DEFAULT 'pending', ADD COLUMN assets_found INT NULL, ADD COLUMN findings_found INT NULL, ADD COLUMN report_status VARCHAR(20) NOT NULL DEFAULT 'pending', ADD COLUMN report_id UUID NULL, ADD COLUMN report_error TEXT NULL;
  ALTER TABLE scan_run_task ADD COLUMN parse_status VARCHAR(20) NOT NULL DEFAULT 'pending', ADD COLUMN parse_error TEXT NULL, ADD COLUMN assets_found INT NULL, ADD COLUMN findings_found INT NULL;
  ```
  See [Automatic scan planning](docs/pages/user-guide/scans/index.md).
- New scan objectives: *Network scan*, *DNS enumeration*, *Secrets scan*, *Dependency audit* and *IaC audit*.

- **Code repositories on projects.** A project can hold any number of git repositories (`https://` or `git@` clone URLs), managed on its new **Repositories** tab or through `/api/repositories`. Each repository is mirrored by an asset of type `repository`. Each one has its own authentication: none (public), an access token encrypted at rest with the API's Data Protection keys (never returned by the API), or the runner host's own git credentials (SSH keys, credential helper). **Scan** starts a *Code audit*. For each tool, the runner makes a shallow clone into a temporary directory, runs the tool inside it, uploads the report with the scanned commit and deletes the clone. Findings are attached to the repository's asset, their locations link to the file at the scanned commit on GitHub, GitLab and Bitbucket, and the repository shows when it was last scanned and at which commit. Runners fetch tokens just before cloning, from an endpoint that only answers service accounts while a scan of that repository is queued, and pass them to git through a host-scoped credential helper, never in command lines or URLs. Repository targets entered on the **Scans** page are attached to the project and scanned the same way; before, those scans ran in the runner's working directory without the code. The runner image now includes `git` and the SSH client. The database schema adds the `project_repository` table and `repository_id` / `commit_sha` columns to `command_schedule`, `scan_run` and `scan_run_task` (no migration is provided; see the [destructive upgrade](docs/pages/installation/upgrading.md)). See [Code repositories](docs/pages/user-guide/projects/repositories.md).
- Added **Gitleaks** secret scanning (`gitleaks-dir-sarif`), run with `--redact` so secret values are not stored, and parsed by the SARIF parser. It is part of the *Code audit* and *Full reconnaissance* objectives for code repositories.
- Added an **OpenAI-compatible (custom endpoint)** AI provider. It takes a base URL, an optional API key and a model, so Reconmap can use any server or service with an OpenAI-compatible API without changing `ai-providers.json`: Ollama, LM Studio, llama.cpp, vLLM and LiteLLM on your own infrastructure, or hosted APIs such as OpenAI and Anthropic. A **Preset** list on the AI settings page fills in the base URL and model for each of these. Providers in `ai-providers.json` can declare their own `Presets`, and an `openai-compatible` provider can now take its endpoint from a `baseUrl` field instead of a fixed `Endpoint`. The Docker Compose API service maps `host.docker.internal` to the host, so the API container can reach model servers running there, on Linux too. See [Using your own model server](docs/pages/administration/configuration/ai-providers.md#using-your-own-model-server).
- Added Atlara as a selectable AI provider. It uses the existing `openai-compatible` adapter against `https://api.atlara.ai/v1`, stores its API key encrypted alongside the other provider keys, and defaults to the `DeepSeek-V4.1-Flash` model.
- Added AI API (aiapi.network) as a selectable AI provider. It uses the existing `openai-compatible` adapter against `https://api.aiapi.network/v1`, stores its API key encrypted alongside the other provider keys, and defaults to the `deepseek-v4.1-flash` model.
- Added Infer by Flow7 as a selectable AI provider. It uses the existing `openai-compatible` adapter against `https://infer.flow7.org/v1`, stores its API key encrypted alongside the other provider keys, and defaults to the `infer/claude-opus-5-5:low-cost` model.
- Added LLMTR as a selectable AI provider. It uses the existing `openai-compatible` adapter against `https://llmtr.com/v1`, stores its API key encrypted alongside the other provider keys, and defaults to the `qwen/qwen3.8-flash` model.
- Assets are a free-form tree. Any node can have a parent, so a host can hold its ports and a web application its paths and files (for example `example.com` > `443/tcp` > `https://example.com` > `/.env`). An asset has a free-form `type` instead of the closed type list, a JSON `attributes` object for tool-specific data (port, protocol, service, version, HTTP status...), the `source` that discovered it, and `first_seen_at` / `last_seen_at`. The project's Assets tab shows the tree with expandable nodes, assets can be created under a parent and edited (`PUT /api/assets/{id}`), the asset page shows its ancestors, attributes and nested assets, and `GET /api/assets` accepts `parentId`, `rootsOnly` and `type`. The Nmap parser now nests open ports under their host, and the AI parser accepts nested assets. See [Assets](docs/pages/user-guide/projects/assets.md).
- The demo data generator also creates project templates and scans with parsed results, totals and report status. `testing/scripts/populate_demo.sh` works on systems where pip cannot install global packages, and exits with an error when the upload fails.
- **Up-to-date screenshots in the manuals**, including pages that had none: scans, runners, assets, code repositories, the command catalog, webhooks and more. `docs/scripts/screenshots` imports the demo data and retakes them all.

### Changed

- **Breaking (runners and dashboard):** the browser terminal uses protobuf messages and the `reconmap-terminal.v2` WebSocket subprotocol. Upgrade the dashboard and the runners together. Non-ASCII terminal output is now displayed correctly.
- **Breaking (API):** removed `PATCH /api/runners/{clientId}/boot` and `/ping`, replaced by the runner channel, and `/api/ws`, which accepted anonymous connections and had no use.
- **Reorganised documentation.** The manuals at <https://reconmap.com> are now grouped into *Getting started*, *User guide*, *Installation*, *Administration*, *Integrations* and *Development*, with an overview page for each. Pages that covered the same topic (data export and import, system health, AI settings, integrations, clients and organisations) were merged, and old addresses redirect to the new ones.
- **Breaking (database, API and runners):** runners claim jobs through `/api/runners/channel` instead of polling `/api/commands/schedules`, and `POST /api/scans/tasks/{id}/status` was removed. Upgrade runners, the API and the `opa` image together, and create the new `job` table: see [Job leasing](docs/pages/installation/upgrading.md#job-leasing).
- **Breaking:** recurring schedules are evaluated by the API in UTC instead of by each runner in its own time zone. An occurrence is skipped while the schedule's previous job is unfinished. Invalid cron expressions are rejected, and `@every` is no longer supported.
- Repository clone credentials are only given to the runner that is running a job for that repository, instead of to any service account while a scan was queued.
- **Safer Docker Compose defaults.** `compose.yaml` no longer publishes Postgres (5432), Redis (6379), RabbitMQ (5672), RustFS (9000, 9001) or OPA (8181) on the host. Before, they listened on every network interface, and Docker's port rules bypass host firewalls such as `ufw`. They are now reachable only by the other containers. `compose.dev.yaml` publishes them on `127.0.0.1` for local development (`docker compose -f compose.yaml -f compose.dev.yaml up -d`). If you connect to these services from the host, use that file, `docker compose exec`, or an SSH tunnel. The `runner` service no longer maps port 5520, which clashed with the MCP server and pointed at nothing (the runner listens on 10000). See [Network ports](docs/pages/installation/network-ports.md).
- **More useful support page.** The **Support** page (`/support`) now builds a structured report for troubleshooting: dashboard build and language, browser details (time zone, languages, window size, online and cookie state), Keycloak realm and client, context path, and the live state of the API, database, key-value store, message queue, MCP server, attachments storage and notifications connection, or the error when the API cannot be reached. Your name is no longer included, only your ID and role. The page is simpler, the copy button reads **Copied** for a couple of seconds after copying, and **Check services again** refreshes the checks. See [Support information](docs/pages/administration/operations/support-report.md).
- The **Command output parsers** page (`/system/integrations`) is now **Commands** (`/system/commands`), with two tabs: the **Command catalog**, listing every tool loaded from the catalog with its executable, target types and number of usage examples, and the **Output parsers**. The menu entry under *Help & Support* is renamed accordingly.
- Scans without AI (the rule-based plan) now run only each tool's default example, ordered by phase (recon, discovery, enumeration, vulnerability, analysis). A *Web scan* runs Nmap, shcheck and testssl in that order, and a *Code audit* now also runs Gosec.
- The Bandit and Gosec examples now pass `--exit-zero` and `-no-fail`. Before, both tools exited with an error when they found issues, so the runner marked the task as failed and uploaded no report.
- The AI output parser now receives the tool name together with the example description.

- The **Ollama** AI provider's default base URL is now `http://host.docker.internal:11434/` instead of `http://localhost:11434/`, so the API container reaches an Ollama server running on the Docker host out of the box. A base URL already saved in AI settings is kept; installations that saved `http://localhost:11434/` under Docker Compose should change it. Outside Docker, set the base URL to your Ollama host.
- **Breaking (API and database):** Findings no longer have a `visibility` setting. The `visibility` field is removed from the finding API, the `finding` table and the finding model definition. No migration is provided: the column is removed from the fresh schema, and existing databases keep it with its default.
- **Breaking (API, database, Keycloak realm and policy):** the `client` user role was removed, leaving administrator, superuser and user. The `client` realm role and `client-group` are gone from `infra/keycloak/realm.json`, which is only imported into a new realm. On an existing installation, delete them in Keycloak. Users that still have the `client` role must be reassigned by hand (no migration is provided). Client organisations and their contacts are unchanged.
- **Breaking (database, API, events and data import):** *Vulnerabilities* are now called *findings*, because not every result is a vulnerability (some are informational). The `vulnerability` and `vulnerability_category` tables, the `vulnerability_template` view and the report `include_vulnerabilities_overview` option became `finding`, `finding_category`, `finding_template` and `include_findings_overview`; the REST routes are now `/api/findings` and `/api/findings/categories`; the message queue topic and events (`finding.created`...), OPA resources, MCP resources and prompts, the dashboard routes, translations and docs follow. Existing databases must be recreated (see the [destructive upgrade](docs/pages/installation/upgrading.md)) and data exports made before this release cannot be imported. The "Top vulnerable assets" dashboard widget is now "Top assets by findings"; users who enabled it must enable it again. Earlier entries below keep the old wording.
- **Breaking (Kubernetes):** the raw manifests under `infra/k8s/resources/` were removed; the Helm chart (now `2.0.0`) is the only supported Kubernetes deployment, and `helm template` produces plain YAML. The chart no longer creates the namespace (use `--create-namespace`), embeds no database schema or realm, and renders no API `appsettings.json`: the API takes per-environment overrides as environment variables. Pods meet the `restricted` Pod Security Standard and have probes, resource requests/limits and (for the datastores) NetworkPolicies. PostgreSQL, Redis and RabbitMQ are StatefulSets. Credentials come from one generated Secret or `secrets.existingSecret` instead of plaintext values. Public URLs derive from `hosts` and `tls`, with optional Gateway API `HTTPRoute`s. OPA and RustFS are now deployed by the chart. This also fixes Keycloak being pointed at the application database. See [infra/k8s/README.md](infra/k8s/README.md).
- Docker images are named consistently as `ghcr.io/reconmap/<component>`: `ng-api` is now `api` (the `ng-api` name is no longer published) and `keycloak-custom` is now `keycloak`. The PostgreSQL schema, the Keycloak realm and login theme, and the OPA policy are baked into new `postgres`, `keycloak` and `opa` images instead of being bind-mounted by Compose; the database init scripts moved to `infra/postgres/initdb`, and the committed theme jar was removed (it is built by the Keycloak image). The API image runs as a non-root user, so its Data Protection keys are stored in `/home/app/.aspnet/DataProtection-Keys`; an existing Compose volume that holds keys under `/root` is not picked up, so secrets the API stored encrypted (AI provider keys, mail settings) must be entered again.
- **Breaking (database, API and data import):** Assets use UUIDv7 ids and `vulnerability.asset_id` is a UUID. The asset `type` field is now a free-form lowercase label of up to 50 characters, and `tags` and the new `attributes` stay JSON. An asset is now unique by name under its parent within a project, instead of by name within the project. Existing databases must be recreated (see the [destructive upgrade](docs/pages/installation/upgrading.md)); data exports made before this release cannot be imported. `testing/scripts/generate_demo_data.py` generates an asset tree. The report template variable `asset.type` still works and contains the type.
- Command results are stored per asset: a duplicate asset no longer discards the rest of the batch, assets found again are not duplicated, and an asset referenced by a vulnerability is looked up in its own project (before, a name match in another project could be reused).
- Form action buttons in the dashboard are presented the same way everywhere: separated from the fields by a rule, right-aligned, with Cancel first and the positive action (Save, Send, Unprotect) last. Modal dialogs, including the API token and password generator dialogs, use the dialog footer. Developers use `FormActions` from `components/forms/FormActions` for forms that are not in a modal.
- Checkboxes in dashboard forms are presented consistently: the text sits next to the box, without a separate field label or an "Is" prefix (for example "Enabled" and "Template"), and selection checkboxes in tables have accessible labels.
- Creating a runner, a custom field or an API token now happens in a modal dialog instead of a separate page (runners) or an inline form (custom fields, API tokens). The `/runners/create` route was removed.
- Every delete action in the dashboard now asks for confirmation with an in-app dialog. Deleting projects, tasks, vulnerabilities, reports, report templates, assets, attachments, clients, contacts, users, project members, scheduled commands, custom fields, vulnerability categories and notifications was previously immediate. The actions that used the browser's `window.confirm` (comments, webhooks, runners, integrations, notifications and API tokens) use the same dialog. Developers use the `useConfirm()` hook from `components/ui/useConfirm`.
- The dashboard reads and writes all API data through TanStack Query hooks in `src/dashboard/src/api/`, instead of mixing them with requests made by hand in components. After a change, every list and page showing the changed data refreshes, wherever the change was made. A failed save, delete or other action now always shows an error message; before, many of them failed silently or showed a success message. Developers write new API calls as described under *Talking to the API* in `src/dashboard/CONTRIBUTING.md`.
- The dashboard shows toast notifications with its own small component instead of the `react-hot-toast` dependency. Toasts are shown with `toast.success(message)` and `toast.error(message)`, replace the former `actionCompletedToast` and `errorToast` helpers, and can be dismissed with a button. The fixed "Action completed" and "An error has occurred" headings were removed.
- The documentation site is now built with [Zensical](https://zensical.org) instead of MkDocs. Page addresses and redirects have not changed. See [docs/README.md](docs/README.md).

### Removed

- The runner no longer connects to Redis. It only read a notifications queue that nothing wrote to. The `redis` section of the runner's configuration (`config-runner.json`, `config-reconmapd.json`) and the `RMAP_REDIS_*` variables are now ignored and can be deleted.
- **Breaking:** the project credential vault is removed, to keep Reconmap focused on pentest management rather than secret storage. This removes the project **Vault** tab, the vault item edit page, the password generator, the `/api/secrets` endpoints, `GET /api/projects/{id}/secrets` and the `vault` table. Copy any credentials you still need into a password manager before upgrading; existing databases can then run `DROP TABLE IF EXISTS vault;`. Data imports skip a `vault` section from older exports. See [Upgrading a Reconmap instance](docs/pages/installation/upgrading.md).

### Fixed

- The runner page no longer crashes with *Terminal requires a parent element* when the browser terminal cannot connect. The terminal keeps retrying, and the error goes away once it connects.
- The dashboard crashed when GitHub rejected the request for the *Reconmap releases* or *Community discussions* widget, for example because of rate limiting. The widget now shows an error message instead. Both widgets also reuse GitHub's answer for an hour, so they hit the rate limit less often, and no longer mention assigned tasks when they are empty.
- A scan whose last two tools finished at the same moment could stay *Running* forever and never generate its report.
- A runner started while the API was unreachable never picked up scheduled commands, although it appeared online, until it was restarted. It now keeps polling until the API answers.
- Runners stopped picking up scheduled commands, reporting scan results and pinging the API once the access token obtained at startup expired (30 minutes with the default realm), until they were restarted. The runner now renews its token before it expires, including while a long command is running.
- Deleting several selected findings at once in the dashboard deleted nothing, but reported that they were deleted. The dashboard now deletes each selected finding with its own request and reports an error if any of them fails.
- Users deleted together from the users list stayed in the list until the page was reloaded.
- Editing a client in the dashboard downloaded its two logos again on every keystroke.
- Parsing a tool's output no longer loses every finding in it when one finding repeats. Duplicates were only checked against *open* findings and not within the same output, but the database rejects any finding with the same project, asset and summary whatever its status, so the whole batch failed to save while still being counted and notified as new. Findings are now skipped when they match a stored finding of any status (a closed finding that a later scan reports again is not added again) or one earlier in the same output, and a failure to save marks the scan's parse as *Failed* instead of reporting findings that were not stored.
- Creating runners and reading user details failed with `401 Unauthorized` from Keycloak 26.8.2 onwards. Keycloak 26.8.2 (CVE-2026-19688) only accepts Admin REST API tokens that carry the new `kc-admin-api` client scope, and the API's `api-client` did not request it. The bundled realm now defines `kc-admin-api` and assigns it to `api-client` as a default scope. Existing installations do not re-import the realm and need a one-off change; see [Keycloak 26.8.2 and later](docs/pages/installation/upgrading.md#keycloak-2682-and-later).

### Security

- **Login brute-force protection.** The bundled Keycloak realm now turns on brute-force detection, which was off: after 5 failed logins an account is locked for 1 minute, longer with every further 5 failures up to 15 minutes, and failure counts reset after 12 hours. Lockouts are temporary, so nobody can lock the administrator out for good. Failed logins are recorded as `LOGIN_ERROR` events in the Keycloak log, and the `dashboard` client no longer accepts the password grant (*Direct access grants*), which nothing in Reconmap used. Existing installations do not re-import the realm and need a one-off change; see [Login brute-force protection](docs/pages/installation/upgrading.md#login-brute-force-protection) and [Securing a Reconmap server](docs/pages/administration/security/server-hardening.md#login-brute-force-protection).
- Fixed a mass-assignment flaw in `PUT /api/findings/{id}` and `PUT /api/tasks/{id}`. Both copied every field in the request body onto the stored row, so a user who could edit a finding or task in one of their projects could move it into a project they are not a member of (by sending another `projectId`) and rewrite its author (`createdById`). Moving a finding or task to a project the caller cannot access is now rejected with `403`; sending the current project again is still accepted. `createdById`, and `isTemplate` on findings, are ignored on update. Task assignees can still be changed. See [Tasks](docs/pages/user-guide/projects/tasks.md#moving-a-task-to-another-project) and [Finding details](docs/pages/user-guide/findings/details.md#moving-a-finding-to-another-project). Credit: @NotAFlightRisk (Iain).
- Fixed a privilege escalation where any authenticated user could make themselves an administrator by sending `{"role": "administrator"}` to `PATCH /api/users/{id}` for their own account. Only administrators can now change roles, and nobody can change their own role; unknown roles are rejected with `400`, and repeating the current role is accepted as a no-op. The role field of the user edit form is disabled when you edit your own account. See [User roles](docs/pages/administration/users/roles.md#changing-roles). Credit: @NotAFlightRisk (Iain).
- Upload hardening: attachment uploads are now limited by the API configuration (`Storage:Uploads` in `config-ngapi.json`): 20 MB per file, 10 files per request and a file type allow-list by default, and command output uploads are limited to 10 MB. Oversized files are rejected with `413`, disallowed types with `415`. The size of uploads can no longer overflow the stored `int` size, and the MIME type of an attachment is derived from its extension instead of being echoed from the client. Existing attachments are also served with the derived type. The OpenAPI document and the Swagger UI are only served in the Development environment. See [Attachment limits](docs/pages/administration/configuration/attachment-limits.md).

### Changed

- The dashboard cancels in-flight requests that are no longer needed: queries are aborted when their component unmounts or their key changes, and the search results, task and vulnerability lists, project tabs, and asset, task and client pages drop a stale response when the filter, page or route changes. Attachment uploads and the system data import show a "Cancel" button while they run and are aborted if the page is left. Client logos no longer leak object URLs.

- The API handles unhandled exceptions in one place and answers with a `500` RFC 9457 problem details response that does not include the exception message. The duplicate console and Serilog request-failure logging was removed, and the system data import reports `<entity>: import failed.` instead of the underlying database error (the details are in the API log).
- The attachment upload area accepts dragged and dropped files, highlights while a file is dragged over it, and shows the selected files as a list with their size and a button to remove each one. The upload button appears once files are selected and shows how many files will be uploaded. Limits are shown as a compact line under the prompt.
- The "Client cache" tab on the System usage page lists the cached dashboard queries (key, status, observers and last update) in a table, with the "Invalidate all queries" button above it.
- **Breaking (database, API, MCP and runner):** Projects, tasks, reports and vulnerabilities now use UUIDs instead of sequential integer ids, so their ids cannot be guessed or counted. Projects, tasks and reports use time-ordered UUIDv7 ids, and vulnerabilities use random UUIDv4 ids so the id does not reveal when a finding was created. The routes (`/api/projects/{id}`, `/api/tasks/{id}`, `/api/reports/{id}`, `/api/vulnerabilities/{id}` and their sub-routes), the `projectId` filters and fields, the `parentId` of comments and attachments, the `ids` of the bulk task update and delete, the MCP tools, resources and prompts (`reconmap://projects/{id}`), the dashboard URLs, and the `projectId` the runner sends with command output all use UUIDs. A malformed id returns `404 Not Found`. All other entities (users, organisations, assets, attachments, comments, notifications, runners and so on) keep integer ids. Vulnerability lists are ordered by creation time, with the id as tie-breaker. See [Identifiers](docs/pages/development/architecture.md#identifiers).
- **Breaking (database and data import):** The schema is edited in place without a migration, so existing databases must be recreated with the [destructive upgrade](docs/pages/installation/upgrading.md). An incremental upgrade does not work for this release, and runners must be upgraded together with the API. System data export files made before this release contain integer ids for these entities and cannot be imported. `testing/scripts/generate_demo_data.py` generates UUIDs for them.

- Tabs on the project, client, user, task and vulnerability details pages open the same way. Tabs no longer repeat their name as a heading (for example "Tasks", "Assets", "Project details", "Description" and "Attachment list"). Action buttons such as "New task", "New asset…", "New vulnerability", "New revision…", "Run AI triage" and "Generate remediation instructions with AI" sit in a toolbar row at the top of the tab, and the "view full audit log" link sits in the same row on the user Activity tab.
- **Breaking (API and database):** Projects no longer have a `visibility` setting. The `visibility` field is removed from the project API, MCP resources and tools, the `project` table and the project model definition. Access to a project is controlled only by its members. No migration is provided: the column is removed from the fresh schema, and existing databases keep it with its default, so they still accept new projects.
- **Breaking (API):** Notes are now called comments everywhere. `/api/notes` is now `/api/comments`. `POST /api/comments` takes `{ parentType, parentId, content }`, where `parentType` is `project`, `task` or `vulnerability`, and returns the created comment with `201 Created`. `GET /api/comments` returns `400 Bad Request` for other parent types and honours `limit`. Deleting a comment is limited to its author, administrators and superusers (`403 Forbidden` otherwise).
- **Breaking (database):** The `note` table is now `comment`, and its `visibility` column is removed. The schema is edited in place without a migration, so existing databases must be recreated with the [destructive upgrade](docs/pages/installation/upgrading.md). An incremental upgrade does not work for this release.
- **Breaking (system data import):** The `notes` entity is now `comments`. Files that use `notes` are still accepted, and the `Visibility` field of older exports is ignored. Comments cannot be exported.
- The comments panel on the project and vulnerability pages is redesigned. A composer sits at the top, comments are shown as cards with their author and relative time, and deleting asks for confirmation. Comments are added inline instead of through a modal dialog. The composer is hidden from roles that cannot comment. The vulnerability tab labels are translated.
- The OPA authorization policy uses the `comments` resource type instead of `notes`.

- Dashboard page titles and headers are more consistent: create pages are titled "New …" and edit pages "Edit …" (replacing "… details"), list and export/import headings use sentence case, the browser tab title is the same as the page heading, the page heading comes before the section label, the vulnerability title includes its external ID, the search results heading reads `Results for "…"`, and the not-found page has a top-level heading. Page titles and headers are now translatable.
- Dashboard buttons and navigation menu items use "New …" instead of "Create" or "Add" (for example "New task", "New Jira integration" and "New from template"). Form submit buttons read "Save" on both create and edit pages, replacing "Create", "Add" and "Update".
- The dashboard timezone list comes from the native `Intl.supportedValuesOf("timeZone")` instead of the `countries-and-timezones` library, reducing the bundle size.
- The dashboard formats relative dates ("5 minutes ago") with the native `Intl.RelativeTimeFormat` instead of the `react-time-ago` and `javascript-time-ago` libraries, reducing the bundle size.
- The advanced search page groups the form and the recent searches into boxes, lays the entity checkboxes out in a row, and explains when no entity is selected. Keywords are URL-encoded on submit, matching the header search box.
- Browser support: only the latest two versions of Chrome, Firefox and Safari are supported. The dashboard build targets (`browserslist`) and the [browser requirements](docs/pages/getting-started/browser-requirements.md) page were updated accordingly.
- The dashboard shows a colour icon next to each task priority in the tasks table and on the task details page: 🔵 Lowest, 🟢 Low, 🟡 Medium, 🟠 High, 🔴 Highest. The priority names are translated (Spanish, French and Chinese).
- The dashboard shows emoji instead of SVG images for the task status (☑ done, ☐ to do or doing) and the target icon in the asset and report version dialogs. The `vite-plugin-svgr` build dependency is removed.
- **Breaking (database and API):** User foreign key columns now use the `_id` suffix instead of `_uid`: `created_by_uid` → `created_by_id` (in most tables), `owner_uid` → `owner_id` (`vault`) and `assigned_to_uid` → `assigned_to_id` (`task`). The matching JSON fields are renamed too (for example `createdByUid` → `createdById`, `assignedToUid` → `assignedToId`, and the `assignedToUid` query parameter on `GET /api/tasks` → `assignedToId`). Existing databases must rename the columns before running this version; see [Upgrading a Reconmap instance](docs/pages/installation/upgrading.md).
- **Breaking (database):** Records created by the system rather than a user now have a `NULL` `created_by_uid` instead of pointing at a fake user with id `0`. The `created_by_uid` columns are nullable, the placeholder user row is no longer inserted, and the `Initialised` audit entry has a `NULL` actor. Fresh installations are unaffected. Existing databases are not migrated: they must be recreated, or altered by hand (drop the `NOT NULL` on each `created_by_uid` column and delete the user row with id `0`) before running this version.
- **Breaking (API):** `POST /api/commands/recommend` now takes an `objective` and returns `{ strategy, recommendations: [{ order, commandId, commandName, usageId, executablePath, arguments, rationale }] }` with fully resolved arguments (previously `recommendedArguments` could contain unreplaced placeholders). The dashboard no longer calls it; it creates scans through `POST /api/scans`.
- The dashboard "User activity over time" line chart is now a "User activity" heatmap: a GitHub-style calendar of user actions per day over the last 20 weeks, with a tooltip per day.
- `GET /api/system/usage` now returns a typed camelCase response and accepts optional `from` and `to` query parameters. **Breaking:** `attachments.total_count` / `total_file_size` are now `attachments.totalCount` / `totalFileSize`, and `queueLengths` is replaced by `queues` (RabbitMQ queue depth) plus `redis` and `ai`. The old `queueLengths` read Redis lists (`email:queue`, `tasks:queue`, `notifications:queue`) that the API never wrote to, so they were always empty.
- The System usage page is now split into tabs (AI usage, Storage, Infrastructure, Client cache) instead of one long page.
- The "Client queries cached" row moved from the usage table to its own "Client cache" section on the System usage page.
- The dashboard "API health" widget is now the "System health" widget (widget key `system-health`, replacing `api-health`; previously saved layouts that contain the old widget no longer show it). It lists the API, database, key-value, message queue, MCP server, SSE and attachments status, with response times, and links to the System health page. The System health page shows the same information.
- `GET /api/system/health` now checks the message queue for real (it was hardcoded as reachable), runs checks concurrently, and returns `latencyMs` for the database, key-value and message queue servers.
- Dashboard loading states are now consistent: pages keep their headings and actions while only the data region loads, tables show skeleton rows under their headers, dashboard widgets keep their card, and the spinner is a compact inline indicator instead of a page-sized one.
- Restructured the C# servers: `src/api/src` is now `src/server/Api`, `src/api/McpServer` is now `src/server/Mcp`, and the single `src/api/tests` project is split into `src/server/Api.Tests` and `src/server/Mcp.Tests`. The solution file is `src/server/Reconmap.slnx`. Run `dotnet test` from `src/server`. No change to the Docker image or runtime behaviour.
- The MCP server no longer queries the database directly: its tools and resources call the same application services (`IProjectService`, `ITaskService`, `IVulnerabilityService`, `IRunnerService`) as the REST API controllers, so the list and lookup logic lives in one place. No change to API or MCP output.
- **Breaking (database):** Upgraded PostgreSQL from 17 to 18.6 (`postgres:18.6-alpine`) in Docker Compose, the Kubernetes manifests and the Helm chart. PostgreSQL 17 data directories cannot be opened by PostgreSQL 18, so existing installations must dump the database and restore it into the new container before starting it. The Compose and Kubernetes definitions set `PGDATA=/var/lib/postgresql/data` explicitly, because PostgreSQL 18 images default to a different data directory that would not be on the persistent volume.
- Switched the Docker Compose Open Policy Agent image from `openpolicyagent/opa:1.20.2-istio` to the standard `openpolicyagent/opa:1.21.2`, since the API queries OPA over HTTP and does not need the Istio variant. The policy tests in CI use the same image.
- Updated the Docker Compose RustFS (S3-compatible object storage) image from `rustfs/rustfs:1.0.0-beta.8` to `rustfs/rustfs:1.0.1`.
- Dashboard: migrated routing from React Router v7 (`react-router-dom`) to React Router v8 data mode. The router is now created with `createBrowserRouter` and rendered with `RouterProvider`, and `react-router-dom` is replaced by `react-router`. This has no visible effect on URLs or pages.
- The attachments table "Uploaded by" column and file mimetype now show the values the API returns. The attachment list also includes each file's creator, which was previously missing.
- Dashboard: when the API answers `401 Unauthorized`, the dashboard now clears the stored OIDC session and restarts login through the OIDC client (`signinRedirect`) instead of reloading the context path. Concurrent 401s trigger a single redirect, and a repeat 401 within 10 seconds of a redirect no longer redirects again, which prevents redirect loops.

### Removed

- Dashboard: the `friendly-mimes` dependency was replaced by a small built-in MIME type name lookup. Types it does not know are shown as-is.

- Comments no longer have a public or private setting. Every comment is visible to anyone who can access the project or vulnerability it belongs to. The user manual's claim that public comments are included in pentest reports was never implemented, and it has been removed. Comments are not included in reports.

- **Breaking (dashboard languages):** Portuguese and German translations are removed. Users whose language is set to `pt` or `de` fall back to English, and the language selector no longer offers them. Keycloak's `supportedLocales` no longer includes `pt`. Existing Keycloak realms must remove `pt` from their supported locales, and users with `pt` as their locale must pick another language. Unused translation strings have also been removed from the remaining languages.

### Added

- Added Cheaper Inference as a selectable AI provider. It uses the existing `openai-compatible` adapter against `https://api.cheaperinference.com/v1`, stores its API key encrypted alongside the other provider keys, and defaults to the `gpt-5.4-mini` model.
- Added cheapaimodel as a selectable AI provider. It uses the existing `openai-compatible` adapter against `https://api.cheapaimodel.ai/v1`, stores its API key encrypted alongside the other provider keys, and defaults to the `deepseek-v4-1-flash` model.
- The dashboard shows the upload limits (maximum file size, number of files and allowed file types) next to the attachment and command output upload controls and validates files before uploading. The limits come from the new `GET /api/system/upload-limits` endpoint.
- The task form (create and edit pages) has a **Status** dropdown with Todo, Doing and Done. New tasks default to Todo.
- Users can leave comments on tasks. The task details page has a **Comments** tab, using the same comments panel as projects and vulnerabilities, and the API accepts `parentType: "task"` on `POST /api/comments` and `GET /api/comments`.
- The audit log records comment creation as well as deletion.
- Spanish and French translations for the comments panel.
- The project tasks heading shows the completed tasks as a progress bar instead of the "(x/y completed)" text.
- The projects list has a **Task progress** column, shown as a progress bar, instead of the **# Tasks** column, which was always empty. `GET /api/projects` returns `numTasks` and `numCompletedTasks` for each project.

- Demo data generator (`testing/scripts/generate_demo_data.py`) produces data that resembles a real engagement: real vulnerability and project categories, realistic findings with CVSS scores, assets, tasks, reports, notes, members, runners, scan runs and their tasks, command schedules, webhooks, notifications, and audit log entries. Pass `--seed` for reproducible output.
- Data import (`POST /api/system/data`) accepts `project_members`, `notes`, `notifications`, `reports`, `runners`, `scan_runs` (with nested `Tasks`), `command_schedules` and `webhooks`.
- Run scan: scans are now stored on the server (new `scan_run` and `scan_run_task` tables, `GET/POST /api/scans`, `GET /api/scans/{id}`, `POST /api/scans/tasks/{id}/status`). Starting a scan opens its page, which shows each tool's exact command, rationale, status and error; it keeps running if you navigate away and is listed under the new **Scan history** page and the **Recent scans** list on **Run scan**. **Existing installations must create the new tables**, see [Upgrading a Reconmap instance](docs/pages/installation/upgrading.md).
- Runner: reports scan task progress (running, succeeded, failed) to the API and uploads command output (stdout or output file) to `POST /api/commands/outputs` so findings and assets are parsed into the project. Upgrade runners together with the API.
- Dashboard: the Configure tab now lists each widget in its own row with the description below the title, and has Select all / Unselect all buttons.
- Dashboard: new "System usage" widget (widget key `system-usage`, requires `system.*`) showing AI calls, tokens and estimated cost for the last 30 days, attachments count and size, key-value server memory and messages waiting in queues, with a link to the System usage page.
- System usage page: AI usage and cost. Every call to the configured AI provider is now recorded in a new `ai_usage` table (provider, model, feature, project, user, input and output tokens, latency, success, estimated cost). **System → Usage** shows calls, error rate, tokens, estimated cost and latency (average and p95) for the last 7, 30 or 90 days, tokens and cost per day, and breakdowns by feature, model, project and user. Estimated cost uses the new optional **Input price** and **Output price** (USD per 1M tokens) AI settings; without them only tokens are tracked. **Existing databases must create the `ai_usage` table**, see [System monitoring](docs/pages/administration/operations/monitoring.md).
- System usage page: Redis memory and key count, and RabbitMQ queue depth (messages waiting and consumers) for every queue the API uses.
- MCP server: anonymous `GET /health` endpoint (database and Redis checks). The REST API probes it through the new optional `Mcp:HealthUrl` setting (`MCP_HEALTH_URL` in Docker Compose) and reports `mcpServer` in `GET /api/system/health`, shown on the System health page and dashboard widget.
- Dashboard: the **Configure** tab has a **Save and close** button next to **Save**. It saves the selected widgets and switches back to the **View** tab. **Save** keeps you on the Configure tab, as before.
- MCP server: Docker image `ghcr.io/reconmap/mcp` (built and pushed by the new `mcp-build-push` workflow) and an `mcp` service in Docker Compose (`app` profile, port `5520`). New optional `MCP_PUBLIC_URL` and `Keycloak:RequireHttpsMetadata` settings; the latter overrides the default of requiring HTTPS Keycloak metadata outside Development, for both the REST API and the MCP server. See [MCP Server](docs/pages/integrations/mcp-server.md).
- MCP server: prompts `triage_vulnerabilities` and `executive_summary` (each takes a `projectId` and requires read access to the project). Tools and resources are now split into one class per entity.
- MCP server: parameterized resource templates `reconmap://projects/{id}`, `reconmap://projects/{id}/vulnerabilities` and `reconmap://vulnerabilities/{id}`, with the same project-membership and OPA checks as the tools. See [MCP Server](docs/pages/integrations/mcp-server.md).
- MCP server: OAuth login for MCP clients. The server publishes OAuth protected resource metadata (`/.well-known/oauth-protected-resource`) and answers unauthenticated requests with a `WWW-Authenticate` challenge pointing to it, so clients such as the MCP Inspector can sign in through Keycloak. New public Keycloak client `mcp-client` (PKCE) for MCP clients, since Keycloak rejects anonymous dynamic client registration. New optional settings `Mcp:PublicUrl` and `Mcp:AllowedOrigins`. CORS for the MCP server now allows only the configured origins and the MCP Inspector defaults.
- MCP server: every request now requires a Reconmap API token or a Keycloak access token, and tools and resources apply the same project-membership and OPA rules as the REST API. Non-privileged users only see their own projects, and runners are limited to administrators and superusers. See [MCP Server](docs/pages/integrations/mcp-server.md). Previously the server was unauthenticated and returned all data.
- The audit log now records creations and updates of projects, assets, vulnerabilities, tasks, organisations, users, secrets and reports. Previously only deletions and a few creations were recorded.

### Fixed

- The API image now ships a secret-free `appsettings.json`. It was excluded from the build context, so the image had no base configuration and the Helm chart's environment overrides had nothing to override. Passwords and client secrets are never baked in; Compose and the chart supply them as environment variables. `config-ngapi.json` and its mounts were removed, `appsettings.Production.json` now only holds logging, and local development secrets live in `appsettings.Development.json`. The stale `/App/` mounts in `compose.dev.yaml` were removed.
- Task details: the status dropdown did not save changes, because it sent only the `status` field to the task API, which replaces the whole task and rejects partial bodies. It now sends the full task, and the page refreshes to show the new status.
- Vulnerability comments: the Save button was visible to every role, a success message appeared before the comment was saved, and failures were not reported.
- Deleting a comment no longer treats the empty `204 No Content` response as an error.
- Creating a comment no longer lets the client set the comment's own `id` or `createdAt`: the endpoint now takes a request DTO.

- Demo data generator: the generated import no longer fails with `Unknown entity` errors for `targets`, `documents`, `jira_integrations` and `azure_devops_integrations`. Assets replace targets, and the generator now references the categories seeded by the database.
- The advanced search page's "Recent searches" section showed nothing when the list was empty, and a failed request crashed the page. It now shows a message for the empty and error states, and each recent search links to an encoded results URL.
- Notifications state was out of sync between the header bell and the Notifications page: marking notifications as read (one, selected or from the bell) only refreshed the component that made the change, so the unread count stayed stale elsewhere. All notification writes now invalidate the shared notifications cache, and new notifications received over SSE refresh the page as well.
- Command output processing failed for every upload with `ReflectionTypeLoadException` (`Azure.AI.OpenAI` ... `cannot reduce access`): parser discovery threw when any loaded assembly could not be fully loaded. It now skips the types that cannot load.
- Uploading a command output failed with `404 Command not found`, and `GET /api/commands/{id}/usages/{usageId}` returned an empty `commandId`: usage definitions are rebuilt on every access, so the owning command id set at startup was lost. The lookup now sets it on the returned usage.
- Run scan queued every recommended tool with the literal arguments `{}`, so the runner tried to execute a program called `{}` and failed. The API now returns resolved commands (executable and arguments), the dashboard schedules exactly those, and the runner refuses to run any command line that still contains a `{{{placeholder}}}`.
- Run scan ignored the chosen objective and replaced placeholders with wrong sample values (for example scanning `localhost`). Tools are now selected per objective and target type, host/URL/domain placeholders are derived from the target, and tools recommended by the AI that are not in the catalog or do not apply to the target are discarded.
- Run scan did not report failures: HTTP errors when queuing were swallowed. The dashboard now shows the server's message when a scan cannot be started.
- Runner: command lines with quoted arguments were split on every space.
- Audit log: failed requests, such as a delete of an entity that does not exist, were recorded as successful actions. Only successful requests are audited now.
- Audit log: creating a vulnerability, task, organisation or user recorded the entry before the row had an ID, so the context stored `"id": 0`. The entry now includes the new ID.
- Dashboard: hiding the "Reconmap releases" or "Community discussions" widget hid the other one, because their components were swapped.
- Search returned every task, vulnerability, project and template instead of only the matches. The API now filters tasks, vulnerabilities and projects by the `keywords` query parameter (case-insensitive, matched against the name, summary or description), and `/api/vulnerabilities` honours `isTemplate`, so vulnerability template search no longer returns regular vulnerabilities. Searches containing a `%` no longer break the results page.

## [3.3.0] - 2026-10-13

### Changed

- **Breaking:** Renamed "agents" to "runners". A runner is a machine where commands, models and AI agents run, in the same way as runners in GitHub Actions and other CI/CD platforms. The rename covers:
    - Dashboard: the **Agents** page is now **Runners** (`/runners`, `/runners/:runnerId`), and the dashboard widget is **Runners**.
    - API: `/api/agents` is now `/api/runners`, and the boot and ping endpoints moved to `/api/runners/{clientId}/boot` and `/api/runners/{clientId}/ping`. The MCP resource `reconmap://agents` is now `reconmap://runners`.
    - Database: the `agent` table is now `runner`. Existing installations must run `ALTER TABLE agent RENAME TO runner;` before starting the new API.
    - Runner configuration: `config-agent.json` is now `config-runner.json`, and the `agentDirectory` key is now `runnerDirectory`.
    - Docker and Kubernetes: the image `ghcr.io/reconmap/agent` is now `ghcr.io/reconmap/runner`, and the Compose service and profile `agent` are now `runner`.
    - Repository: `src/agent` (the `reconmapd` runner) is now `src/runner`, and `src/runner` (the `rmap` CLI) is now `src/cli`. The Go module `reconmap/agent` is now `reconmap/runner`, and the shared library functions `AgentBoot` and `AgentPing` are now `RunnerBoot` and `RunnerPing`.
    - Release assets: the SBOMs are now `runner-sbom.spdx.json` and `cli-sbom.spdx.json`.
    - Runners and the API must be upgraded together, because runners call the renamed endpoints.
- Restructured the repository: `apps/` was renamed to `src/`, and the contents of `cli/` (`agent`, `runner`, `shared-lib`, plus its `Makefile`, `README.md` and Golang tooling) were moved into `src/`. Paths in GitHub workflows, Dependabot, Docker Compose, Kubernetes manifests and the documentation were updated accordingly. Go import paths are unchanged.
- **Breaking (database schema):** Keycloak is now the source of truth for user identity. The `user` table no longer stores `username`, `email`, `first_name`, `last_name`, `active`, `created_at`, `updated_at`, `last_login_ts`, `timezone` or `mfa_enabled`. The API merges these from Keycloak into responses, and editing a user writes identity fields to Keycloak and app fields (role, short bio, preferences) to the database. Language is stored as the Keycloak `locale` instead of `preferences.dashboard.language`. Existing installations must follow [Upgrading user identity storage](docs/pages/installation/upgrading-user-identity.md) before running the new API.
- Moved language, theme and timezone from the separate "Your preferences" page into a **Preferences** section of the user edit form (`/users/{id}/edit`). Preferences are read-only for everyone except the user they belong to. The API rejects changes to `locale`, `timezone` and `preferences` made by anyone else, including administrators, with `403 Forbidden`. The `/users/preferences` page and the "Your preferences" menu entry have been removed.
- Users can now be edited in full from the dashboard: `PATCH /api/users/{id}` accepts names, email, username, active status, locale, timezone and role. Deleting a user also removes it from Keycloak. MFA status is read-only and comes from Keycloak.
- Improved the runner pages in the dashboard:
    - The **Add runner** form moved from the runners list to its own page at `/runners/create`. The runner credentials are displayed on that page after the runner is created.
    - The runners list, runner details and add runner pages have a page header and breadcrumbs.
    - The runners list has a **Refresh** button to reload the list on demand.
    - The runner details page shows every detail the runner reports: ID, client ID, enabled state, version, hostname, OS, architecture, CPU, memory, IP address, listen address, and last boot and ping times.

### Fixed

- Normalize Keycloak role group names (#272) (sean0407 <sean0407@gmail.com>)
- Fixed the **Enable MFA** action on the user profile doing nothing. The dashboard called `POST /api/users/{id}/actions`, which the API did not implement, and reported success regardless. The endpoint now adds the Keycloak `CONFIGURE_TOTP` required action so the user is asked to set up an authenticator app at next login, and the dashboard shows an error when the request fails.
- Fixed creating users from the dashboard failing with HTTP 400 ("Unable to create user: 400"). The API required a `subjectId` that the client never sends; it is now assigned from Keycloak during creation, so the request is no longer rejected by model validation.
- Fixed user creation sending role groups to Keycloak in the wrong case. Groups are now sent in lowercase (for example `administrator-group`), matching the realm configuration (#271).
- Fixed vulnerability creation and editing with a blank optional CVSS score. Empty scores are now saved as `null` instead of being submitted as invalid empty decimal values.
- Fixed webhook API requests failing because they referenced an undefined ASP.NET authorization policy. Webhook access now uses Reconmap's central OPA policy, which restricts it to `administrator` and `superuser` roles.
- Added secret-safe API startup diagnostics for listener and dependency configuration, emitted directly to standard error as well as through the configured logger, explicit lifecycle logs when startup is cancelled or the host stops, and direct request-pipeline exception diagnostics.
- Fixed a critical authorization bypass in the agent browser terminal. `/term` now requires a valid dashboard access token with the `administrator` or `superuser` role, validates issuer/audience/authorized party claims, enforces the configured dashboard origin, and no longer accepts credentials in URLs. Credit: @hackchang.
- Fixed a cross-tenant authorization bypass in unscoped API GET requests. Low-privilege users and clients are now limited to explicitly authorized, membership-scoped data; notification operations are recipient-scoped; vault, vulnerability, attachment, and note access is enforced in the API data layer; system data export/import and global ticketing integrations are administrator-only; and Jira/Azure DevOps tokens are no longer serialized in API responses. Credit: @hackchang.
- Fixed `NullReferenceException` in `AuditAttribute` when an action is executed under a null user context (such as a service account or user not resolved to the DB).
- Fixed agent ping/boot authorization by allowing dynamically registered service accounts (agent clients) to bypass database user checks in the global OPA authorization filter.
- Removed the hardcoded static Keycloak client `reconmapd-client` to guarantee all agents are registered dynamically.
- Fixed Keycloak token retrospection error ("token is not active") during agent (`reconmapd`) login due to missing audience mapping on dynamically created agents.
- Fixed typo in default agent configuration Client ID, correcting it from `reconmapd-cli` to `reconmapd-client`.
- Suppressed DB user resolver warning ("No subject found in db for user") for Keycloak service account (agent) requests.
- Resolved peer dependency conflict in dashboard between `@typescript-eslint` and TypeScript 7 by adding a package override for TypeScript in `apps/dashboard/package.json`.

### Added

- Added AnonRouter as a selectable AI provider. It reuses the existing OpenAI-compatible chat client against `https://api.anonrouter.ai/v1`, stores its API key encrypted alongside the other provider keys, and requires an explicit model identifier (no default model is assumed).
- Added a GitHub Actions workflow that runs the OPA policy tests when Rego policy files change.
- Added HTTP status code validation in Go agent client calls, ensuring `reconmapd` logs an error when the REST API returns a non-2xx response.
- Automatically add/ensure URL targets as project assets/targets in the selected project when a scan is initiated.
- Added AI-powered scan planning and tool recommendation: a new target-centric scan planner (`ScanTargetForm`) analyzes target inputs (URL, domain, IP, hostname, code repository), detects target type, and requests a tailored, ordered execution plan from the API via `POST /api/commands/recommend`.
- Created C# API recommendation engine (`ToolRecommendationService`) supporting two-tier recommendation (AI-enhanced plan if an LLM provider is configured, falling back to a rule-based matching engine).
- Added direct tool chaining via scheduled runner jobs (users can queue all recommended tools to the queue at once).
- Added agentic vulnerability triage: when scans discover new vulnerabilities, the AI autonomously produces a structured triage report (severity, exploitability, attack surface, immediate actions, false-positive check) for each finding during background processing.
- Added on-demand vulnerability triage: a new **Triage** tab on vulnerability detail pages lets analysts request a fresh AI triage assessment at any time via `POST /api/vulnerabilities/{id}/triage`.
- Added `TriageVulnerabilityAsync` to `IAiService` with a purpose-built rapid-triage prompt; works with any configured AI provider (Ollama, Azure OpenAI, OpenRouter).
- Improved `EnrichAssetAsync` / asset suggest-commands prompt to produce a tactical plan (recommended tools, exact runnable commands, key indicators to look for) instead of generic advice.
- Added AI features documentation page covering all agentic capabilities and the recommended Ollama setup.
- Added a new dashboard scan launcher under **Scans -> Start from URL** that ensures a URL asset exists for the selected project before preparing a URL-capable command usage.
- Implemented Azure OpenAI and OpenRouter/OpenAI chat client integrations in the C# API's `AiService` utilizing `Microsoft.Extensions.AI.OpenAI`, allowing admins to configure cloud LLM providers in the dashboard settings instead of being limited to local Ollama installations.
- Integrated Open Policy Agent (OPA) / Rego for centralized attribute-based access control (ABAC).
- Enforced project visibility constraints ensuring users with the Client role can only view their assigned projects.
- Added detailed audit logging for failed OPA authorization checks (`opa_authz_failed`).
- Implemented an experimental Model Context Protocol (MCP) server under `apps/api/McpServer` to expose Reconmap tools and resources (projects, tasks, findings, agents) to AI assistants.

### Removed

- Removed command management CRUD pages (Add, Edit, Details, List, Add Usage) and components (Form, UsageForm, Table, Badge, Outputs) from the dashboard to simplify platform workflow.
- Removed manual command selection dropdowns from the scan execution pages.
- Removed the "Vulnerabilities storage action" dropdown from the dashboard scan execution form.
- Removed `uint`/`ushort` types from all API entity models and service/controller signatures, replacing them with `int` throughout. This eliminates the EF Core `ConfigureConventions` workaround (which was converting `uint`→`bigint` and `ushort`→`int` for PostgreSQL compatibility) since all IDs and foreign keys are now native `int`, matching the existing `SERIAL`/`INT` PostgreSQL column types directly. No database migration is required.

### Changed

- Switched Docker Compose to the official Keycloak image, mounting Reconmap's realm import and theme provider and defining its readiness check in Compose.
- Refactored AI provider configuration into a validated `ai-providers.json` catalog, generic encrypted key/value persistence, a data-driven dashboard form, and a shared chat-client factory. OpenAI-compatible routers can now be added without provider-specific database columns or application UI changes.
- Upgraded the Docker Compose Open Policy Agent image to `openpolicyagent/opa:1.20.2-istio` and simplified equivalent user/client collection authorization rules with OPA 1.20's `or` keyword.
- Updated target scans to execute recommended tools automatically and transparently, showing live queuing status (Pending, Queuing, Queued, Failed) without requiring manual tool selection or manual queue triggers.
- Renamed the submit button in the scan target form from "Analyze & Recommend" to "Start scan" to align with the automated scan execution workflow.
- Simplified Scans navigation menu, consolidating "Run once", "Run on schedule", and "Start from URL" into a single, unified "Run scan" page.
- Changed the project license from Apache License 2.0 to the MIT License. The root `LICENSE`, the documentation license page, and the license labels in the API, dashboard, and agent Docker images and the agent/runner GoReleaser packaging now reflect MIT.
- Hidden the command usages selection dropdown in the scans execution and import pages in the dashboard UI, delegating usage selection internally.
- Updated scans to always require a target project where the findings will be saved, both on the frontend dashboard and on the C# API backend `UploadOutput` endpoint.
- Fixed type mismatch (uint key parameters) in C# controller tests.
- Removed the **Documents** feature (document library, CRUD pages, dashboard widget, API endpoints, MCP resource, and OPA policy entries) to simplify the product surface and focus on intelligence and insights rather than record-keeping.
- Removed the ability to execute commands manually using the `rmap` CLI runner tool, including the `command run` subcommand, associated runner packages, and manual execution tests.
- Removed the "Desktop" terminal environment option and instructions for manual `rmap` execution from the Scans page in the React dashboard UI, standardizing on agent-driven browser terminal executions.
- Added a comprehensive `NOTES.txt` post-installation message to the unified `reconmap` Helm chart detailing service URLs, port-forwarding instructions, and default credentials.
- Added a `Makefile` to the unified `reconmap` Helm chart under `infra/k8s/helm-charts/reconmap` to validate (lint), install, uninstall, and retrieve values/manifests.
- Created a unified `reconmap` Helm chart under `infra/k8s/helm-charts/reconmap` that packages the complete platform stack (Dashboard, API, Keycloak, PostgreSQL, Redis, RabbitMQ) into a single, cohesive, and configurable installation.
- Added RabbitMQ deployment and service manifests to the Kubernetes configuration, and registered the corresponding RabbitMQ connection settings in the API ConfigMap.
- Added "Agents" dashboard widget to show status of registered security agents.
- Added "Top vulnerable assets" dashboard widget to show assets with the highest count of active findings.
- Added an interactive CVSS v4.0 calculator component (`CvssCalculator.jsx`) that opens in a native HTML `<dialog>` launched from a field addon button next to the vulnerability vector input.

### Changed

- Migrated the relational database storage provider from MySQL to PostgreSQL. This includes swapping the C# API database provider from `Pomelo.EntityFrameworkCore.MySql` to `Npgsql.EntityFrameworkCore.PostgreSQL`, registering global type conversions in Entity Framework Core to map unsigned types (`uint`, `ushort`) to signed types, porting the SQL schemas and default data to PostgreSQL-compatible syntax, updating Docker Compose and Kubernetes/Helm orchestrations to deploy PostgreSQL, and updating all documentation and environment templates. Removed custom database build registries (`ghcr.io/reconmap/rest-api-db`) to utilize the official, trusted `postgres:17-alpine` database image everywhere, mounting schemas locally in Docker Compose and using ConfigMaps in Kubernetes/Helm. Simplified EF Core entities by removing redundant explicit column mappings, relying on runtime `snake_case` conventions, and configuring timezone-aware `TIMESTAMPTZ` and UTF-8 encoding options.
- Standardized Docker Compose project and container naming settings by explicitly defining project name `reconmap` at the root of `compose.yaml`, removing all custom static `container_name` properties to support environment scaling/flexibility, and updating all internal API configuration files, env secrets, and Kubernetes/Helm manifest container specs to resolve services directly via Docker network DNS names.
- Renamed all remaining occurrences and configuration properties of the old UI name `web-client` to `dashboard` across application config files, user preferences, C# API claims transformations, Helm chart templates, compose orchestrations, Kubernetes manifests, Keycloak realm mappings, and developer/user documentation.
- Standardized terminology by unifying on "vulnerability" / "vulnerabilities" instead of using "finding" / "findings" interchangeably, updating C# API parser properties, queue names, event types, report generation variables, Go CLI models, React dashboard views, and documentation.
- Consolidated Docker Compose configuration by migrating all development overrides from `apps/api/compose.yaml` to the root `compose.dev.yaml`, deleting the redundant compose file, and utilizing Docker Compose profiles (`profiles: ["app"]` with `COMPOSE_PROFILES=app` in `.env`) to allow default run-all and dev-exclude startups.
- Standardized the REST API (`ngapi`) port to `5510` across all Kubernetes raw manifests, Helm templates, values, and port-forwarding scripts, aligning with local development configuration.
- Updated network ports documentation (`docs/pages/installation/network-ports.md`) to correctly reflect all ports used by the application components (including Keycloak, RabbitMQ, and Rustfs).
- Standardized entity and parameter naming by renaming all remaining references of "target/targets" to "asset/assets", and renamed asset "kind/kinds" to "type/types" across the database schema, C# API entities, Go CLI models, and React dashboard components.
- Replaced the third-party `@uiw/react-md-editor` component in the React dashboard with a custom, lightweight markdown editor featuring a native `<textarea>`, a basic formatting toolbar (bold, italic, headers, links, code, lists), and a tabbed edit/preview view.
- Standardized vulnerability metrics strictly on the CVSS v4.0 standard, replacing generic metric properties with explicit `cvss_score` and `cvss_vector` fields.
- **Dashboard**: Replaced the vendor-specific `keycloak-js` library with the standards-based `oidc-client-ts` + `react-oidc-context` for OIDC authentication. Token refresh is now handled automatically via `automaticSilentRenew`, and the custom `KeyCloakService` singleton has been replaced by a leaner `AuthService` module. The Keycloak server itself is unchanged; only the browser-side client library was swapped.


### Removed

- Removed the deprecated and obsolete `dashboard` Helm chart (`infra/k8s/helm-charts/dashboard`) in favor of the unified `reconmap` Helm chart.
- Removed the "Popular commands" widget from the dashboard as commands are now static/hardcoded.
- Removed command search capability from both the React dashboard search results and the Go `rmap` runner CLI tool, as commands are now static.
- Removed the `@uiw/react-md-editor` dependency from the dashboard application.
- Removed all support for OWASP Risk Rating metrics across the database schema, C# API entities, Go CLI models, and React dashboard components.
- Removed project-level vulnerability metrics settings (`vulnerability_metrics` column).
- Removed obsolete references and configuration mounts for `data/attachments` (templates are now packaged inside the API container).
- Removed support for generating and previewing reports in HTML and TXT formats (only Word, Markdown, and Typst remain).
- Removed report preview functionality from the dashboard and API.

### Changed

- Integrated report revisions as a dedicated "Reports" tab directly within the project details page, rather than keeping it as a standalone page.

### Added

- Added ability to select multiple notifications and perform bulk actions (mark as read, mark as unread, delete).
- `ReportGenerationProcessor` background service to generate report files asynchronously via RabbitMQ.
- Unified secrets management using a central `.env` file, enabling runtime environment variable overrides for both the C# API (using ASP.NET Core environment mapping) and the Go CLI/agent (using dynamic reflection overrides), which removes the need to hardcode secrets inside application JSON configuration files.
- Added Trivy, Semgrep, Bandit, and Snyk security commands configured to output to SARIF and process results using the SARIF parser.
- Added CycloneDX Software Bill of Materials (SBOM) JSON parser (`CycloneDxParser`) and the `Syft` tool command to extract dependency packages as assets and associate vulnerability scanning findings.

### Changed

- Migrated the real-time notification push mechanism from WebSockets to Server-Sent Events (SSE), utilizing standard ASP.NET Core JWT Bearer authentication via custom query parameter token extraction, and removed redundant Connection headers from SSE response streams to prevent connection aborts.
- Refactored the dashboard reports list page to listen to SSE events and automatically trigger query cache invalidation for seamless, real-time page refreshes.
- Refactored report creation in `ReportsController` to delegate generation to a background queue, returning a `202 Accepted` status immediately.
- Updated reports retrieval query to return pending reports and disabled download/email options in the dashboard until report generation is complete.
- Renamed integrations that push data to third-party services (Jira, Azure DevOps, and Webhooks) from processors to publishers (e.g. `JiraPublisher`, `AzureDevopsPublisher`, `WebhookPublisher`).
- Renamed command output processors to Command Parsers (e.g. `NmapParser`, `SarifParser`, etc., implementing `ICommandParser`).
- Moved commands and usages definitions fully into C# code (using reflection and string-based keys) rather than database tables, keeping them closely aligned with their corresponding output parsers.
- Updated Go CLI runner and agent to support string-based command and usage IDs.
- Integrated the Password Generator directly into the Credential Vault creation and editing forms (`VaultSecretForm` and `VaultItemEdit`) as an interactive native HTML modal next to the secret value field, rather than keeping it as a standalone page.
- Moved the "Scanners" settings page to the "Help & Support" layout under a new "System information" section label as "Command output parsers", grouping it alongside System Health and System Usage.

### Removed

- Database tables `command` and `command_usage`.
- `Commands Library` navigation and views (CRUD pages) from the React dashboard UI.
- Standalone "Password generator" page and route from the dashboard and navigation sidebar.
- Standalone global "Vault" page and menu link, keeping only the project-level Vault interfaces.

- Support for parsing SARIF results files in the API using the `Sarif.Sdk` library to import security findings.
- **System of Intelligence** features:
  - **Generic LLM Parser**: A new command output processor that uses LLMs to parse results from any security tool into structured assets and findings.
  - **Automated Finding Remediation**: Automatically generates remediation instructions using AI for newly discovered findings.
  - **Intelligent Finding Deduplication**: Prevents duplicate findings from being created in the same project/target.
  - **Asset Scan Strategist**: New "Enrich" endpoint for assets that provides AI-generated scan recommendations and next steps.
- Jira integration for findings: push findings to Jira as issues.
- Azure DevOps integration for findings: push findings to Azure DevOps as work items.
- Integrated Webhooks, Jira, and Azure DevOps under a new "Integrations" management section.
- API token authentication feature for programmatic access without JWT.
- Support for "Full" and "Read-only" token scopes.
- Management UI for API tokens in System settings.
- Ability to add and remove Reconmap agents from the Dashboard
- Mail settings UI for SMTP/IMAP configuration, plus background delivery of report emails with the selected report revision attached.
- Collapsible and expandable sidebar in Dashboard side-menu layouts, with browser-persisted state.
- React Error Boundary support to protect dashboard layouts and subcomponents against unhandled runtime crashes, featuring diagnostic error details and retry options.

### Fixed

- Fix Web Client API URL configuration in Kubernetes by adding the missing `/api` prefix to `reconmapApiUrl` in `dashboard-configmap.yaml`.
- Fix Kubernetes deployments crash loop by wrapping the liveness probe execution in a shell (`/bin/sh -c`) for the `mysql` and `keycloak` deployments.
- Fix MySQL database initialization on Kubernetes by adding the missing user and password environment variables to `mysql-deployment.yaml`.
- Fix Kubernetes DNS service name resolution in the API configuration by updating the database, cache, message queue, and storage hostnames in `ngapi-configmap.yaml`.
- Renamed Kubernetes `web-client` manifest filenames, resource names, and labels to `dashboard` for consistency, and updated the Helm chart template files and Makefile targets accordingly.
- Fix report templates deletion and creation by implementing the missing template upload `POST` endpoint in the API, cascade-deleting associated attachments on template deletion, and adding react-query invalidation and refetching on the frontend.
- Fixed Entity Framework Core row-limiting operator warning in documents query by adding explicit order by.
- Fixed missing push notifications after asynchronous report generation by ensuring Notification database records are persisted before broadcasting SSE ping via RabbitMQ.
- Fixed false-positive CORS errors and immediately aborted connections in Firefox/Chrome caused by React 18 Strict Mode mounting/unmounting behavior with Server-Sent Events.
- Fix `ReferenceError: SearchUrls is not defined` crash in dashboard Search Results page.
- Fix dashboard audit page crash due to useLocation hook context mismatch by resolving the react-router/react-router-dom package inconsistency.
- Fix Go agent docker build command path and context mismatch in `.github/workflows/cli-binaries-build-deploy.yml` and `cli/agent/Makefile` by referencing the correct build context (`cli`).
- Fix agent scheduler signature discrepancy in `cli/agent/internal/app_test.go` to restore test compilation and success.
- Fix compilation error in `cli/shared-lib/pkg/api/functions_test.go` by updating the `models.CommandUsage` mock and assertions to use `Description` instead of `Name`.
- Fix Docker Compose resource conflict error (`services.keycloak conflicts with imported resource`) in `apps/api/compose.yaml` by replacing the `include` directive with `extends` for compatibility across various Docker Compose versions.
- Complete the previously half-implemented report-by-email flow by queuing delivery through RabbitMQ and sending the generated report attachment to the selected recipients.
- Fix pagination logic in the API that incorrectly defaulted to the last page, causing incomplete results in projects, findings, and other lists.

### Changed

- Consolidated local API Docker Compose configurations by merging `apps/api/src/compose.yaml` into `apps/api/compose.yaml`, updating references in Makefiles and development guides.
- Renamed repetitive API directory path from `apps/api/app` to `apps/api/src` to align with standard project layout conventions, and updated all project files, test project reference, GitHub workflow, compose setups, and development guides.
- Upgrade React Dashboard third-party dependencies (including ESLint, Vite, TypeScript, i18next, and React)
- Restructured Docker Compose configuration to utilize the `include` directive, making the top-level `compose.yaml` the production-grade source of truth while inheriting and applying development/local overrides in `apps/api` and `apps/api/src`, eliminating config duplication.
- Migrated message queue from Redis to RabbitMQ for improved reliability and scalability.
- Upgrade to MySQL 9.6
- Disable MySQL performance schema by default
- Simplify and optimise docker images
- Replace `pocoglot` with an OpenAPI Generator pipeline based on `data/model-definitions/definitions/*.yaml` for Golang and Typescript artifacts.
- Move CLI code from own repository to the main one.
- Move Web client code to `apps/dashboard` and rename to Dashboard.
- Rewrote API in C# (.NET 10) and moved to `apps/api`.
- Reorganized data files into `data/` directory (imports, model definitions, attachments).
- Upgrade to Vite 8

### Removed

- Remove unused code in web client using knip

## [3.0.0-alpha]

### Added

- Add French language translations
- Clone task feature
- Add user location (city, country) to audit log table
- Add 'Onboarding' project to new instances to help with initial setup
- Add logging level and handlers to config file
- Add Chinese translation (Thanks, [Zhaoyonghua](https://github.com/scanner521)!)
- Link to advanced search from sidebar, together with recent search history.
- Add queue lengths to system usage
- Add redis connection to system health page
- Helm chart for web client
- Ability to render reports in plain text formats (Markdown, HTML), in addition to Word.
- 'Mark all notifications as read' button
- Added "Duration estimate" to tasks
- Added Password Generator tool to the UI
- Add integration with Ollama
- Add configuration option to set agent run directory
- Add JSON schema for all config files
- Add German translation by [Eren Kemer](https://github.com/eren-kemer). Thanks!

### Changed

- Refactored UI to use tanstack query and benefit from caching, retries and other niceties.
- Separate full name into first name and last name fields
- Allow to use multiple languages/locales in Keycloak (Spanish, French, Portuguese, ...)
- Move Keycloak healthcheck to the Dockerfile
- Upgrade to Keycloak 26.3
- Menu re-design and polish
- Application logs page removed in favour or centralised log management solutions such as Graylog
- API upgraded to MySQL 8.4 (from 8.0)
- API upgraded to PHP 8.3 (from 8.2)
- API ugpraded to Redis 7.4 (from 6.0)
- Web client upgraded to Vite 5 (from 4)
- Web client upgraded to Yarn 4.4 (from 1)
- Notes (eg Project Notes) have been renamed to Comments
- Comments (aka Notes) are now easier to add directly on the page instead of in a popup.
- Comments page sections redesigned.
- Remove gravatar.com usage
- Moved k8s resources to main repo
- Renamed docker-compose.yml to compose.yaml
- Replace ufoscout/docker-compose-wait with docker compose healthchecks
- Tidy up compose.yaml file
- Removed Docker dependency from the rmap command
- Replace quay.io with ghcr.io
- Change vault cipher to aes-256-gcm
- Move CLI configs from ~/.reconmap to ~/.config/reconmap
- Rename config files from config.json to config-api.json and environment.js to config-ui.js
- Rename Targets to Assets, Vulnerabilities to Findings
- Add project creator as member of project by default
- Converted Web UI config file from JS (Javascript) to JSON.
- Updated code of conduct
- Simplify compose volumes
- Show Reconmap logo on keycloak account page
- Resolved issued with mobile menu navigation

### Removed

- Ability for admin to manually set passwords for new users
- Mobile client repository archived. This officially marks the sunsetting of this feature.

## [2.0.0]

### Added

- [Keycloak](https://www.keycloak.org/) integration

### Changed

- Web client: Upgraded to Chakra v2
- Rest API: Upgraded to Monolog v3

### Fixed

-

## [1.5.0]

### Added

- Configurable project categories
- Web client: Add refresh button to system logs page
- Web client: Allow to remove normal and small organisation logos
- Reporting: Management summary and conclusion added to projects
- Database: Added +900 commands from the Orange Cyberdefense arsenal tool (https://github.com/Orange-Cyberdefense/arsenal)
- Web client: Pagination to the command list
- Web client: Added searchable command dropdown to tasks
- Web client: Filter by assignee in task list page.
- Pagination to project list

### Changed

- Correctly deal with entity dependencies in the db (delete on cascade for most tables)
- Web client: Upgrade to React 18
- Log warning when trying to export invalid entity type
- Web client: The pagination component now can jump to any page

### Fixed

- Web client: Fixed issue with project template tasks not showing
- Web client: Fixed issue on the project creation form creating successful toast on failure

## 1.1.0

### Added

- Add licenses page on the Web client
- Add filters to the vulnerabilities page
- Add setting to allow \* CORS origins
- Add priority filter for tasks
- Add multiple contacts to client (general, billing, technical)
- Add project credential vault (Thanks to Karel Rozhon)

### Changed

- Store user notifications on server (introduces ability to mark notifications as read/unread)

### Fixed

## 0.10.0

### Added

- Add support for vulnerability sub-categories
- Add support for Word/LibreOffice report templates.
- Add ability to launch commands from the Web client and see them running on an embedded terminal
- Add ability to set vulnerabilities as public or private. Private ones are not shown to the customer.
- Add ability to create and delete vulnerability categories
- Add health endpoint to API
- Add new health widget and page to Web client
- Add ability to search for tasks from the CLI
- Add new fields to vulnerabilities: remediation complexity, remediation priority, external ID, references
- Add option to sort vulnerability columns in the frontend
- Add project weekly report
- Add chart widgets to project page
- Add priority field to tasks

### Changed

- Return error messages if imported file is corrupt or invalid
- Change default ports (api=5500, webclient=5510, agent=5520/5530)
- Kubernetes definitions files were updated
- Change license to Apache 2.0
- Allow targets to have sub-targets (eg parent host 127.0.0.1, children ports 80, 443, 22, 3306, ...)
- User preferences (web client theme, dashboard widgets) are stored and retrieved from the server

## 0.9.5

### Added

- Add support for tags in vulnerabilities, commands and targets.
- Add link to API spec docs in the sidebar
- Add application logs to the web client
- Add list of projects as a tab in the client pages
- Add advanced search

### Changed

- Change some forms to show as popups instead of new pages

### Fixed

- Fixed logic that allowed to add existing members to projects.

## 0.9.0

### Added

- Add vulnerability statuses
- Add documents section
- Add archive project option
- Add bulk transition of tasks
- Add automatic password generation for new users
- Add new task due date
- Add new client role

### Changed

- New upload limits
- Rename existing user roles
- Change import/export format to JSON
- Change reports styling

## 0.8.5

### Added

- Introduce new commands views (CRUD)
- Introduce new task status (todo/doing/done) vs (open/closed)
- Add audit to delete target action
- Add full name and short bio fields to users

### Changed

- Upgrade composer dependencies
- Stricter makefiles
- Return client and user information from various other entities
- Use all space available for forms

## 0.8.0

### Added

- Add rules of engagement to projects
- Add delete button to user page
- Add edit task page
- Add collapsable sidebar navigation

### Changed

- Record user agent in audit log

### Fixed

- Fix problem with minimum number of pages in paginator
- Fix link to import project templates

## 0.7.5

### Added

- Add support for notes at the project and vulnerability levels.
- Add makefile database migration target

### Changed

- Change application to no longer fail with the log file is not writable.

## 0.7.0

### Added

- Add basic functionality: clients, projects, tasks, vulnerabilities, ...

[Unreleased]: https://github.com/reconmap/reconmap/compare/3.3.0...main
[3.3.0]: https://github.com/reconmap/reconmap/compare/3.2.2...3.3.0
[1.5.0]: https://github.com/reconmap/reconmap/compare/0.1.0...1.5.0
