# Reconmap documentation

This directory contains the Markdown files that generate the Reconmap user and admin manuals, published at <https://reconmap.com>.

## Structure

Pages live in `pages/`, in one folder per section:

| Folder | Content |
|---|---|
| `getting-started/` | First install, features and demo |
| `user-guide/` | Day-to-day use: projects, scans, findings, reports |
| `installation/` | Deploying and upgrading an instance |
| `administration/` | Configuration, users, security, runners, operations |
| `integrations/` | Ticketing, webhooks, REST API, MCP, CLI |
| `development/` | Architecture and contributor guides |
| `about/` | Community and legal |

The menu is defined under `nav` in `mkdocs.yml`: add every new page to it. When you move or remove a page, add its old path to `redirect_maps` in the same file so existing links keep working. `make docs-build` warns about broken links and pages missing from the menu.

## Dependencies

- Python
- PIP
- Make

## How to run locally

```shell
make
xdg-open http://localhost:8000
```
