---
title: Report template variables
parent: Reports
grand_parent: User manual
---

The variables you can use in a report template depend on its format.

## Word templates (`.docx`)

Word templates use *content controls*. Reconmap replaces the text of each content control whose **tag** matches one of these names:

| Tag | Description |
|---|---|
| `project.name` | Project name |
| `client.name` | Name of the project's client |
| `serviceProvider.name` | Name of the service provider |
| `report.date` | Date the report was generated (dd/mm/yyyy) |

### Assets

Add a bookmark named `assetsTable` inside a table with a header row and a second row to use as the model. Reconmap repeats the second row for each asset of the project, and replaces these tags in it:

| Tag | Description |
|---|---|
| `asset.name` | Asset name |
| `asset.type` | Asset type |

### Findings

Add a rich text content control with the tag `finding`. Reconmap repeats it for each finding of the project, and replaces these tags inside it:

| Tag | Description |
|---|---|
| `finding.summary` | Finding summary |
| `finding.category.name` | Category name |
| `finding.severity` | Risk: none, low, medium, high or critical |

## Markdown and Typst templates (`.md`, `.typ`, `.typst`)

These templates use the [Scriban](https://github.com/scriban/scriban) language, for example `{{ project.name }}`. The only variable available is `project`:

| Variable | Description |
|---|---|
| `project.name` | Project name |
| `project.description` | Project description |
| `project.external_id` | External ID |
| `project.engagement_start_date` | Start date of the engagement |
| `project.engagement_end_date` | End date of the engagement |
| `project.client.name` | Name of the project's client. |
| `project.service_provider.name` | Name of the service provider |

Assets, findings and team members are not available in these formats yet.
