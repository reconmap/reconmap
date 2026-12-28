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

The menu is defined under `nav` in `zensical.toml`: add every new page to it. When you move or remove a page, add its old path to `project.plugins.redirects.redirect_maps` in the same file so existing links keep working. `make docs-build` fails on broken links and anchors. It does not detect pages missing from the menu.

## Screenshots

`scripts/screenshots/screenshot_script.js` takes the screenshots in `pages/images/screenshots/`, and composes the picture of the home page (`pages/images/browser-preview.png`) and the repository README (`images/screenshot.png`), from a running instance (Node.js, Python 3 and curl are required):

```shell
cd scripts/screenshots
npm ci
npx playwright install --only-shell chromium
npm run screenshots
```

It first imports the demo data with `testing/scripts/populate_demo.sh`, unless it is already there, and adds two code repositories, two contacts and two generated reports to a demo project. **Only run it against a development instance.** Runners that are not part of the demo data are left out of the screenshots, but everything else in the instance can appear in them, so review the images before committing them.

| Option or variable | Description |
|---|---|
| `--only runners,findings` | Take only these screenshots |
| `--no-populate` | Do not add any data; the demo data must be there already |
| `RECONMAP_URL`, `RECONMAP_API_BASE_URL` | Default to `http://localhost:5500` and `http://localhost:5510/api` |
| `RECONMAP_USERNAME`, `RECONMAP_PASSWORD` | Default to the [default credentials](pages/installation/default-credentials.md) |

To cover a new page, add an entry to the `screenshots` list in the script. Three images are not generated and must be updated by hand: the two-factor authentication steps (`auth-process-step2-setup-mfa.png`, `auth-process-step3-verify-mfa.png`) and `example-pentest-report-pdf.png`.

## Dependencies

The site is built with [Zensical](https://zensical.org), which `make` installs from `requirements.txt`. You need:

- Python
- PIP
- Make

## How to run locally

```shell
make
xdg-open http://localhost:8000
```
