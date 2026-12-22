---
title: Configuration
---

Some settings are changed in the dashboard, and others in files or environment variables on the server.

## In the dashboard

| Setting | Where |
|---|---|
| [Email (SMTP)](email.md) | **Settings > Mail settings** |
| [AI providers](ai-providers.md) | **Settings > AI settings** |
| [Integrations](../../integrations/index.md) | **Settings > Integrations** |

## On the server

| Setting | What it controls |
|---|---|
| [Secrets](secrets.md) | Passwords and client secrets of every service, in `.env` |
| [Database](database.md) | The API's connection to PostgreSQL |
| [CORS](cors.md) | The addresses the dashboard can be served from |
| [Logging](logging.md) | Log level and destination |
| [Attachment limits](attachment-limits.md) | Size and type of uploaded files |
