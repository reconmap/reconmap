<div style="text-align: center;">

<h1>Reconmap</h1>

[![YouTube](https://img.shields.io/badge/YouTube-Reconmap-red?style=flat&logo=youtube&logoColor=white)](https://www.youtube.com/reconmap)

<h3>Security testing, from scope to report.</h3>
</div>

Reconmap is an open-source platform for running security tests from start to finish. It is built for small and medium security teams: agencies testing for clients, and in-house teams testing what their own developers ship.

Set up the engagement, agree what will be tested, and split the work into tasks. Reconmap runs the scans, collects the results from every tool in one list of findings, and generates the report. It covers web applications, infrastructure, source code and dependencies in the same project.

AI helps plan scans, triage findings and draft fixes. Your team reviews the results and decides what matters. You choose the model, including one running on your own hardware, so client data can stay with you.

![A finished scan in Reconmap, with its workflow from tools to report, findings by risk and recent findings](docs/images/screenshot.png)

## What it does

- **Engagements.** Keep clients, dates, scope notes, assets, tasks and findings together. Start from project templates.
- **Teamwork.** Assign tasks, comment on the work, and control access with roles and single sign-on (Keycloak).
- **Web and infrastructure testing.** Run Nmap, Nuclei, Nikto, ffuf, sqlmap, testssl and others.
- **Code scanning.** Connect Git repositories and check for insecure code, leaked secrets and infrastructure misconfigurations with Semgrep, Gitleaks, Checkov and others.
- **Dependencies and supply chain.** Generate SBOMs and find known-vulnerable packages with Syft, Grype, Trivy and others.
- **Scan automation.** Give it a target and an objective. Reconmap selects the tools, runs them in order and shows progress live. Commands can also be scheduled.
- **AI-assisted triage.** Get a severity check, a false-positive assessment and suggested fixes for each finding.
- **Reports.** Generate reports automatically after a scan, from your own Word, Markdown or Typst templates.
- **Your infrastructure, your model.** Self-host it, run scans from your own machines, and use a local model (Ollama, LM Studio, llama.cpp, vLLM) or any OpenAI-compatible endpoint.
- **MCP server.** Connect your AI assistant to ask about projects, tasks and findings, prioritise results or draft an executive summary. Access is read-only and follows each user's permissions. See the [MCP server guide](docs/pages/integrations/mcp-server.md).
- **Integrations.** Jira, Azure DevOps, webhooks and a REST API.

## Quickstart

You need [Docker](https://docs.docker.com/get-docker/) and [Docker Compose](https://docs.docker.com/compose/install/).

```sh
docker compose up -d
```

Open http://localhost:5500.

Prefer not to install anything? Try the [live demo](https://reconmap.com/getting-started/live-demo/) or use the hosted version at [netfoe.com](https://www.netfoe.com).

## Under the hood

| Component | Stack | Path |
|---|---|---|
| Dashboard | React | [`src/dashboard`](src/dashboard) |
| API | C# / .NET 10 | [`src/server`](src/server) |
| Runner (`reconmapd`) | Go | [`src/runner`](src/runner) |
| CLI (`rmap`) | Go | [`src/cli`](src/cli) |

PostgreSQL for data, Redis for cache, Keycloak for auth.

## Documentation

User, admin and developer manuals: <https://reconmap.com>. See [AI features](docs/pages/user-guide/ai-features.md) for what the AI does, and [AI providers](docs/pages/administration/configuration/ai-providers.md) for model setup and data handling.

## Contributing

- ⭐ **Star this project on GitHub** to show your support, help others discover it and be notified of new releases.
- Fix or extend the [docs](https://github.com/reconmap/reconmap/tree/main/docs).
- Share your ideas or suggest new features on [Discussions](https://github.com/reconmap/reconmap/discussions).
- Contribute to the project by sending pull requests.
- Report bugs in [Issues](https://github.com/reconmap/reconmap/issues).
- Report security vulnerabilities privately through the [advisory form](https://github.com/reconmap/reconmap/security/advisories/new), not in public issues. See the [security policy](SECURITY.md).

Read the [Contributing Guidelines](https://github.com/reconmap/.github/blob/main/CONTRIBUTING.md) first.

## Sponsors and supporters

<p>
  <a href="https://www.digitalocean.com/" target="_blank">
    <img src="https://github.com/reconmap/.github/raw/main/profile/digitalocean.svg" width="201px">
  </a>
  <br/>
  <a href="https://snyk.io/?utm_source=open-source&utm_medium=pg-ptr&utm_campaign=ref-2501-osp&utm_content=pg-cta" target="_blank">
    <img src="https://github.com/reconmap/.github/raw/main/profile/SnykSecureDeveloperBadge.png" width="201px" />
  </a>
</p>
