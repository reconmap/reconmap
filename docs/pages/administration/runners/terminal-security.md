---
title: Terminal security
---

Reconmap's browser terminal starts an interactive shell on the selected runner. Treat access to it as privileged host access.

Only users with the `administrator` or `superuser` role on the Keycloak `dashboard` client can open a terminal. The runner verifies the access-token signature, expiry, issuer, `aud`, `azp`, and `resource_access.dashboard.roles` before upgrading the WebSocket connection. Tokens for `user`, service accounts, or other OIDC clients are rejected.

## Configure the dashboard token audience

The dashboard access token must include `dashboard` in its `aud` claim and use `dashboard` as its `azp` claim. New deployments receive this from the realm import. For an existing realm, add an **Audience** protocol mapper to the `dashboard` client (or its `dashboard-dedicated` client scope) in the Keycloak Admin Console:

1. Set **Included Client Audience** to `dashboard`.
2. Enable **Add to access token** and disable **Add to ID token**.
3. Save the mapper, then have terminal users sign out and sign in again to obtain a new access token.

The expected claim is `"aud": ["…", "dashboard"]`. A terminal log rejection stating `token is not intended for dashboard` indicates that this mapper has not yet been applied or the browser is still using an old token.

## Configure the allowed dashboard origin

Set the runner `validOrigins` setting to the exact origin of the dashboard, including scheme and port and without a path. For example:

```json
{
  "validOrigins": "https://reconmap.example.com"
}
```

The runner rejects upgrades with a missing or different `Origin` header. Configure one runner per dashboard origin when separate dashboard deployments are required.

## Deploy over TLS

Expose a runner terminal through a TLS-terminating reverse proxy in production and access it with `wss://`. Do not expose the runner's plain HTTP listener to untrusted networks. The dashboard passes the access token in the `Sec-WebSocket-Protocol` handshake header, not in the URL; reverse proxies must forward that header unchanged.

The terminal's WebSocket subprotocol is `reconmap-terminal.v2`, plus a `bearer.<access-token>` protocol value. Integrations using the former `?token=` URL parameter must migrate before upgrading.

## Messages

Each binary WebSocket frame holds one protobuf message: `TerminalClientMessage` from the browser (keystrokes or a new window size) and `TerminalServerMessage` from the runner (output or an error). See [Runner protocol](../../development/runner-protocol.md).

The former `reconmap-terminal` protocol, whose frames started with a `0x00` or `0x01` byte, is no longer accepted: the runner answers `401 Unauthorized`. Upgrade the dashboard and the runners together, and reload open dashboard tabs.
