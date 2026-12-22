---
title: Home
tags: [finding-management, penetration-testing, vapt]
---

# Security testing, from scope to report

![A finished scan in Reconmap, with its workflow from tools to report, findings by risk and recent findings](images/browser-preview.png)

Reconmap is an open-source platform for running security tests from start to finish. It is built for small and medium security teams: agencies testing for clients, and in-house teams testing what their own developers ship.

Set up the engagement, agree what will be tested, and split the work into tasks. Reconmap runs the scans, collects the results from every tool in one list of findings, and generates the report. It covers web applications, infrastructure, source code and dependencies in the same project.

AI helps plan scans, triage findings and draft fixes. Your team reviews the results and decides what matters. You choose the model, including one running on your own hardware, so client data can stay with you.

## Find your way

- **[Getting started](getting-started/index.md):** install Reconmap locally and run your first project.
- **[User guide](user-guide/index.md):** projects, scans, findings and reports.
- **[Installation](installation/index.md):** deploy and upgrade an instance.
- **[Administration](administration/index.md):** configuration, users, security, runners and monitoring.
- **[Integrations](integrations/index.md):** Jira, Azure DevOps, webhooks, REST API and MCP.
- **[Development](development/index.md):** architecture and contributor guides.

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
- **MCP server.** Connect your AI assistant to ask about projects, tasks and findings, prioritise results or draft an executive summary. Access is read-only and follows each user's permissions. See the [MCP server guide](integrations/mcp-server.md).
- **Integrations.** Jira, Azure DevOps, webhooks and a REST API.

See the [full feature list](getting-started/features.md).
