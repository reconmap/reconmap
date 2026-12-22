---
title: Support report
---

The **Support** page (**Help & Support > Support**, or `/support`) builds a plain-text report with the details usually needed to troubleshoot a problem. Paste it into a [GitHub issue](https://github.com/reconmap/reconmap/issues) or send it to whoever administers your instance.

![Support page](../../images/screenshots/support.png)

The report contains:

- **Dashboard**: the URL it is served from, the build (git commit) and the interface language.
- **Browser**: user agent, preferred languages, time zone, window and screen size, whether the browser is online and whether cookies are enabled.
- **User**: your user ID and role. Your name and email address are not included.
- **Configuration**: the API, notifications and Keycloak URLs, the Keycloak realm and client, and the context path.
- **Services**: the state of the REST API, database, key-value store, message queue, MCP server and attachments storage (as on [System health](monitoring.md)), and of the notifications (SSE) connection. If the API cannot be reached, the report says so with the error.

**Copy to clipboard** copies the report; the button reads **Copied** for two seconds afterwards. **Check services again** refreshes the service checks.

The report has no passwords or tokens, but it does include your server URLs: review it before posting it publicly.
