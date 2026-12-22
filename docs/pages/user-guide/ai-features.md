---
title: AI features
---

Reconmap uses AI to plan scans, triage findings, draft fixes and read tool output. Your team reviews the results and decides what matters.

An administrator must first choose a model under **Settings > AI settings**. See [AI providers](../administration/configuration/ai-providers.md) for setup, and [Privacy and data handling](../administration/configuration/ai-providers.md#privacy-and-data-handling) for what is sent to the provider.

## Scan planning

Reconmap automates scanning by analyzing target inputs (URL, domain, IP, hostname, code repository) and generating an optimal execution plan:

- **Target Analysis**: When entering a target on the **Run scan** page, the AI identifies the target type and scope.
- **Ordered Tool Recommendations**: The AI receives the usage examples from the [command catalog](scans/command-catalog.md) that fit the target type and objective, and picks and orders the relevant ones (up to 12), along with a written strategy and rationale.
- **Adapted arguments**: The AI may adapt an example's arguments to the target, for example to scan fewer ports or pick other templates. Reconmap checks the result: the target must still be there, the output flags the parser needs must be kept, and there may be no shell syntax, denied flags or paths outside a cloned repository. Arguments that fail a check are replaced by the example's own. Accepted changes are marked **Adapted by AI** on the scan page. See [AI-adapted arguments](scans/command-catalog.md#ai-adapted-arguments).
- **Validated plans**: Only examples from the command catalog that apply to the target type are accepted from the model, and intrusive examples (brute force, exploitation) are never scheduled. If the AI is unavailable or returns nothing usable, a rule-based plan with each tool's default example is used.
- **Tracked execution**: The plan becomes a scan whose tool-by-tool progress is kept on the server and listed under **Scan history**.

## Automatic finding triage (background)

When a scan completes and findings are discovered, Reconmap automatically runs a triage assessment for each new finding. This happens in the background as part of scan result processing — no user action required.

The triage report covers:

- **Severity assessment** — confirms or adjusts the detected risk level with justification
- **Exploitability** — how easily the finding could be exploited in the wild
- **Attack surface** — which systems or data are at risk
- **Immediate actions** — up to three specific next steps for the analyst
- **False positive check** — reasons the finding might not be a real issue

The result is stored with the finding and visible on the **Triage** tab of the finding details page.

## On-demand finding triage

You can also request a fresh triage for any existing finding from the **Triage** tab on the finding details page. This is useful after updating the summary or description, or when you want a second opinion from a different model.

## Remediation generation

On the **Remediation** tab of a finding, click **Generate remediation instructions with AI** to produce step-by-step fix guidance based on the finding summary.

## Asset enrichment / next-step suggestions

On any asset details page, click **Suggest commands** to get a tactical plan including:

- Recommended tools for the asset type
- Exact runnable commands with the asset name substituted in
- Key indicators of compromise to look for

## Automatic parser output analysis

When using the **Generic LLM** output parser for a command, Reconmap passes the raw tool output to the AI to extract structured assets and findings automatically. This allows any tool's output to be ingested without writing a custom parser.
