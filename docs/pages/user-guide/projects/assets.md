---
title: Assets
---

Assets are everything discovered about the target of a project: servers (by host name or IP address), the ports they expose, the paths of a web application, or a file found on a web page such as a leaked `.env`. Assets form a **tree**, so a port sits under its host, and a path sits under the web application that serves it:

```
example.com
└── 10.0.0.5
    └── 443/tcp
        └── https://example.com
            ├── /admin
            └── /.env
```

Open a project and select the **Assets** tab to browse the tree. Use the arrow next to a node to collapse or expand it. Deleting a node also deletes everything nested under it, and the confirmation tells you how many assets that is.

![Project assets](../../images/screenshots/project-assets.png)

![Asset details](../../images/screenshots/asset-details.png)

## Types are free-form

Every asset has an optional **type** (for example `hostname`, `port`, `url`, `parameter`, `file`, `code_location`, `package`, `secret` or `container_image`). The type is only a label that picks the icon and helps you filter. It is not a closed list, so you can type any type and tools can use their own. The form suggests the common ones.

Tools can also attach arbitrary **attributes** to an asset (for example the port number, protocol, service and version of a port, or the HTTP status of a path). They are shown on the asset's page.

## Scope

Every asset has a **scope**, and an optional **note** with the reason for it:

| Scope | API value | Scans |
|---|---|---|
| Pending review | `pending_review` | Allowed. This is the default, also for assets found by tools. |
| In scope | `in_scope` | Allowed. |
| Out of scope | `out_of_scope` | Skipped. |

Set it when you create an asset, or later with **Change** on the **Assets** tab or **Change scope** on the asset's page. An asset that is pending review follows its closest ancestor that has a decision, so taking a host out of scope also takes out its ports and paths. To make an exception, give the nested asset its own scope. Finding an asset again in a later scan does not change its scope.

### How scans skip assets

The scope is checked when a scan starts and again when a runner picks up each command. This includes retries, recurring schedules and commands run by hand in a project, so a change also applies to commands that are already queued.

- **The target is out of scope:** the scan is not started, or the queued job fails with the reason. A host name or address covers all its ports and URLs. A range such as `10.0.0.0/24` covers every address in it. A URL covers everything below it. A repository covers its scans.
- **The target is a range that contains out-of-scope addresses:** they are added to the tool's own exclusions (Nmap, Masscan, naabu, Nuclei and httpx). Tools that cannot exclude addresses are not run on that range.

If several assets match a target, the most specific one decides. If equally specific assets disagree, the target is out of scope.

!!! warning "What is not detected"

    Scope is matched by name and address, on the command line. Keep these limits in mind:

    - Host names are not resolved: taking `10.0.0.5` out of scope does not stop a scan of a host name that points to it.
    - Subdomains are not covered by their parent domain unless they are nested under it in the asset tree.
    - A scan of a whole host is not narrowed when only one of its ports or paths is out of scope.
    - Tools that follow links, redirects or DNS records can still reach other hosts.

## Adding assets

* **Automatically**: output parsers (Nmap, Subfinder, testssl, CycloneDX and the AI parser) create assets, including their hierarchy, when a command result is processed. Assets are identified by their name under their parent, so the same finding in a later scan only updates its *last seen* time and merges its attributes.
* **Manually**: click **New asset** and choose the name, an optional parent and the type.
* **API**: `POST /api/assets` creates an asset, `POST /api/assets/ensure` creates it only if it does not exist yet under the same parent, `PUT /api/assets/{id}` edits or moves it (`scope` and `scopeNote` are kept when you leave them out), and `GET /api/assets?projectId=...` lists the assets of a project (add `parentId=...` for the children of a node, `rootsOnly=true` for the top level, or `type=...` to filter). An asset cannot be moved under itself or one of its own descendants.

## Code repositories

Git repositories added on the project's **Repositories** tab are also assets, of type `repository`. Findings from scans of a repository are attached to its asset. See [Code repositories](repositories.md).

## Findings and assets

A finding can point at any node of the tree through its **Affected asset**, so a finding can be attached to a host, a port or a single file.
