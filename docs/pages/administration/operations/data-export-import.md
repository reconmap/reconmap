---
title: Data export and import
---

Export Reconmap's data to JSON for backups or external processing, and import it into the same or another instance.

## Data export

The data export tool allows you to generate a JSON backup of your Reconmap data.

![Data export](../../images/screenshots/export-data.png)

Go to **Tools > Data > Export data** to download a copy of:

- Organisations (including clients)
- Commands
- Projects, project templates, tasks and assets
- Users
- Findings, finding templates and finding categories
- Audit log

An extract of a JSON export can be seen below:

```json
{
  "projects": [
    {
      "id": "019b2f6e-7c1a-7d3e-9a54-3f0c8b1e2d47",
      "name": "Web server pentest",
      "description": "Test project",
      "isTemplate": false,
      "archived": false
    }
  ]
}
```

To export only the audit log, you can also use the **Export** button on the [audit log](../security/audit-log.md) page.

## Data import

You can restore data from a previously generated export file or migrate data between Reconmap instances using the import tool. It is also a way to share project templates between instances.

![Data import](../../images/screenshots/import-data.png)

Go to **Tools > Data > Import data** to upload a Reconmap JSON export file.

The file is a JSON object whose keys are entity names and whose values are arrays of records. Records use the same property names as the export. Entities are imported in the order they appear in the file, so list parents (for example `projects`) before their children (`tasks`, `assets`, `findings`). Projects, tasks, reports and findings (and the `ProjectId` and `ParentId` fields that point at them) use UUIDs. Exports made before UUIDs were introduced contain integer ids for these entities and are rejected. Accepted entity names:

- `users`, `organisations`, `project_categories`, `finding_categories`, `custom_fields`
- `projects`, `project_templates`, `project_members`, `tasks`, `assets`
- `findings`, `finding_templates`, `comments` (older exports that use `notes` are still accepted), `reports`
- `runners`, `scan_runs` (with nested `Tasks`), `command_schedules`
- `notifications`, `webhooks`, `audit_log`

`commands` and `command_usages` are accepted but ignored, because commands are built into the server. Any other name is reported as `Unknown entity`.

### Generating demo data

`testing/scripts/generate_demo_data.py` generates a realistic dataset for demos and testing:

```bash
python3 testing/scripts/generate_demo_data.py 20 --seed 42 > demo.json
curl -X POST http://localhost:5510/api/system/data \
  -H "Authorization: Bearer $TOKEN" \
  -F "importFile=@demo.json;type=application/json"
```

To generate and upload the data in one step, run `testing/scripts/populate_demo.sh` with an administrator token in `RECONMAP_API_TOKEN`. It takes the same arguments and installs Faker in a virtual environment if it is missing.

The first argument is the number of projects (default 20). Run it against a freshly initialised database: the generator references the categories and the `Reconmap` organisation seeded by the database, and it generates UUIDs for projects, tasks, reports (UUIDv7) and findings (UUIDv4), and ids that start at 1000 for the other tables. Importing the same file twice fails on unique names. Integrations are not generated.
