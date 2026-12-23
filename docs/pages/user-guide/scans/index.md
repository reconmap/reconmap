---
title: Run a scan
---

Enter a target and an objective, and Reconmap chooses the security tools, runs them on a [runner](../../administration/runners/index.md), collects the results and generates a report. The tools it can run are defined in the [command catalog](command-catalog.md).

## Start a scan

![Run scan page](../../images/screenshots/scan-run.png)

1. Open **Scans > Run scan**.
2. Select the project where the assets and findings will be saved. Every scan needs one.
3. Enter the target: a URL, domain, IP, hostname or code repository. A URL target is added to the project's [assets](../projects/assets.md) if it is not there yet.
4. Choose an [objective](#objectives) and start the scan.

The scan page opens. The scan is stored on the server and continues if you close the page: open **Scan history**, or the **Recent scans** list on **Run scan**, to see running and past scans.

Repository targets (`git@...` or `https://....git`) are attached to the project as [code repositories](../projects/repositories.md) and scanned in a fresh clone on the runner.

## Objectives

Each objective only uses catalog examples that list it and whose tool supports the target type (for example Subfinder only for domains, code scanners only for code repositories):

- *Full reconnaissance*: every applicable example.
- *Web scan*, *Network scan*, *DNS enumeration* and *SSL/TLS check* for URLs, domains, hostnames and IPs.
- *Code audit*, *Secrets scan*, *Dependency audit* and *IaC audit* for code repositories.

A target that is [out of scope](../projects/assets.md#scope) in the project is not scanned, and out-of-scope addresses are excluded from scanned ranges. Tools skipped for this reason are named in the scan's strategy.

If no tool supports the chosen objective for the target type, the scan is not started and the reason is shown.

## How tools are chosen

**With an AI provider** configured under **Settings > AI settings**, Reconmap asks the LLM to choose and order examples from the catalog, up to 12. The LLM may adapt an example's arguments to the target (for example fewer ports or other Nuclei tags). Adapted arguments are only used if they pass the [guardrails](command-catalog.md#ai-adapted-arguments), and are then marked **Adapted by AI**; otherwise the example's own arguments are used. Tools that are not in the catalog, do not apply to the target or are intrusive are discarded, and if nothing valid is left the rule-based plan is used instead.

**Without AI**, a scan runs the default example of each matching tool: for example Nmap, shcheck and testssl for a *Web scan*; Bandit, Gitleaks, Gosec, Semgrep, Snyk, Syft and Trivy for a *Code audit*.

## Follow the progress

![Scan workflow](../../images/screenshots/scan-details.png)

![Scan history](../../images/screenshots/scan-history.png)

The scan page draws the scan as a workflow graph that updates while you watch. A scan goes through four stages, from left to right:

- **Run tools**: one node per tool, with the exact command line, its rationale, how long it ran, which runner ran it, and the error when it fails. A failed tool can be run again with **Retry**. The runner runs the tools and uploads their output.
- **Parse results**: one node per tool. Reconmap parses the tool's output into the project's assets and findings (see [command result processing](results.md)) and shows how many *new* assets and findings it added. Assets that already existed and duplicates of open findings are not counted. A parse is *Skipped* when its tool failed or produced no output to parse.
- **Aggregate**: once every tool has finished and every output has been parsed, the new assets and findings of all parsers are totalled. It is *Skipped* when nothing was parsed.
- **Report**: a project report is then generated automatically from the oldest report template (the default Word template unless it was deleted) and listed under **Reports**, named *Scan #&lt;id&gt;*. It is *Skipped*, with the reason, when nothing was parsed or no report template exists.

Each node shows its status: *Waiting* (an earlier stage has not finished), *Queued*, *Working*, *Done*, *Failed* or *Skipped*. The arrows between nodes are animated while data flows into a stage that is working. The totals are also shown above the graph. The scan itself is *Partially failed* when only some tools failed.

The tools are queued as [jobs](../../administration/runners/index.md#jobs), also listed under **Settings > Runners**. Runners execute the command line stored in the scan task. A command line that still contains an unresolved `{{{placeholder}}}` is never executed; the task is marked as failed instead.

## Import results from another tool

![Import scan page](../../images/screenshots/scan-import.png)

To upload the output of a tool you ran yourself, use **Scans > Import scan**. Choosing the command is optional. See [Scan results and parsers](results.md).
