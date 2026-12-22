---
title: Data export
parent: System
grand_parent: User manual
---

This **System data** page allows you to export data to use between multiple Reconmap instances or to be processed by external scripts and systems.

![Data export view](/images/screenshots/export-data.png)

Go to **Tools > Data > Export data**, select one or more entities and click **Export**. The data is exported to JSON. The exportable data are:

- Audit log
- Commands
- Projects and project templates
- Tasks
- Assets
- Organisations (including clients)
- Users
- Findings, finding templates and finding categories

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

To export only the audit log, you can also use the **Export** button on the [audit log](audit-log.md) page.
