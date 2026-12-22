---
title: Scan results and parsers
---

When a tool finishes, its runner uploads the output and Reconmap processes it in the background. The assets and findings in it are created automatically in the project selected for the scan.

## Duplicates

Everything a parser finds is stored as a tree of [assets](../projects/assets.md): re-running a scan does not duplicate what is already there, it only refreshes when each asset was last seen.

Findings are not duplicated either: a parsed finding with the same summary on the same asset as one already in the project is skipped, whatever that finding's status. A finding you closed is not reopened or added again when a later scan reports it.

## Output parsers

![Output parsers](../../images/screenshots/output-parsers.png)

A parser turns a tool's output into assets and findings. The **Output parsers** tab of **Help & Support > Commands** lists all of them, including:

- **Sarif**: Parses Static Analysis Results Interchange Format (SARIF) JSON files (e.g. produced by `gosec`, `semgrep`, `trivy`, or `gitleaks`). It extracts findings, maps severity levels to Reconmap risk levels, maps source code locations to proof of concepts, and copies rule details/descriptions.
- **CycloneDX**: Parses CycloneDX Software Bill of Materials (SBOM) JSON files (e.g. produced by `syft` or `trivy`). It extracts packages/dependencies as assets and embeds finding scanner disclosures as linked findings.
- **Nmap**: Parses Nmap XML files to extract hosts as assets, with their open ports (for example `443/tcp`, including the detected service and version) nested under them.
- **Shcheck**: Parses security header analysis findings.
- **Subfinder**: Parses subdomain discovery outputs.
- **Testssl**: Parses SSL/TLS configuration test outputs.
- **Generic LLM**: Uses AI to extract assets and findings from any text output. See [AI features](../ai-features.md#automatic-parser-output-analysis).

The [command catalog](command-catalog.md#tools-in-the-catalog) shows which parser each tool uses.
