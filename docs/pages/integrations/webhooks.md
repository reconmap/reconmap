---
title: Webhooks
---

Webhooks allow you to receive real-time notifications when certain events occur in Reconmap. When an event is triggered, Reconmap sends an HTTP POST request to the configured URL with a JSON payload.

Webhook configuration is restricted to users with the `administrator` or `superuser` role. Reconmap enforces this through its central OPA authorization policy.

## Configure a webhook

![Webhooks](../images/screenshots/webhooks.png)

1. Go to **Settings > Integrations**.
2. Click on **New webhook**.
3. Provide a **Name** for the webhook.
4. Enter the **URL** where the notification should be sent.
5. (Optional) Enter a **Secret** to sign the requests.
6. Specify the **Events** you want to subscribe to (e.g., `project.created`, `finding.created`, or `*` for all events).
7. Ensure **Enabled** is checked and click **Save**.
