---
title: MCP server
---

Reconmap includes an experimental Model Context Protocol (MCP) server. It lets AI assistants and development tools that support MCP read your projects, tasks and findings. Access is read-only and follows each user's permissions.

The endpoint is `http://localhost:5520/mcp` with the default Docker Compose setup, and uses the Streamable HTTP transport. A server [run from source](../development/mcp-server-development.md) listens on port `5000` instead.

## What it offers

The server exposes these tools:

- `ListProjects`: retrieves a list of active Reconmap projects.
- `GetProjectDetails`: gets the detailed metadata and description of a specific project by its ID.

The server also exposes these Prompts (reusable templates a client can offer to the user). Both take a `projectId`, require read access to that project, and point the model at the project's resources:

- `triage_findings`: prioritise a project's findings, spot duplicates and propose a remediation order.
- `executive_summary`: draft a short, non-technical summary of a project's security posture.

In addition, the server exposes the following Resources (data sources):

* `reconmap://projects`
* `reconmap://tasks`
* `reconmap://findings`
* `reconmap://runners`

And these parameterized resource templates (`{id}` is the UUID of the project or finding):

* `reconmap://projects/{id}`: one project.
* `reconmap://projects/{id}/findings`: the findings of one project.
* `reconmap://findings/{id}`: one finding, with its full details.

Templates check access to the project they belong to, so a user outside the project gets `Access denied.`. A missing ID fails with `Project not found.` or `Finding not found.`.

## Running with Docker

The MCP server has its own image, `ghcr.io/reconmap/mcp`, built from `src/server/Mcp/docker/Dockerfile` (the build context is `src/server`, because the project references the API project) and pushed by the `mcp-build-push` GitHub workflow. In Docker Compose it is the `mcp` service of the `app` profile:

```sh
docker compose --profile app up -d mcp
```

It listens on port `5520` (`http://localhost:5520/mcp`) and reuses the API's `appsettings.json` and the same database, Redis, Keycloak and OPA settings as the API. Settings:

- `MCP_PUBLIC_URL` (`.env`): public URL of the endpoint, passed as `Mcp:PublicUrl`. Set it when the server is behind a proxy or another hostname. Defaults to `http://localhost:5520/mcp`.
- `MCP_HEALTH_URL` (`.env`): URL the REST API probes to report MCP status on the System health page and dashboard widget, passed to the API as `Mcp:HealthUrl`. Defaults to `http://mcp:5520/health`.
- `Keycloak:RequireHttpsMetadata`: the JWT handler requires HTTPS Keycloak metadata outside the Development environment. The Compose service sets this to `false` because the bundled Keycloak uses plain HTTP. Remove it when Keycloak is served over HTTPS. The REST API honours the same setting.

The server exposes an anonymous `GET /health` endpoint (ASP.NET Core health checks for the database and Redis) that returns `{ "status": "Healthy", "checks": [...] }`, with HTTP 503 when a check fails.

## Connect a client

### Clients with OAuth support

The client signs you in with your normal Reconmap account. Set its OAuth client ID to `mcp-client`, without a secret.

For OpenCode, add to `opencode.json`, then run `opencode mcp auth reconmap` (or just start OpenCode and use the server; it opens the browser for the Keycloak login):

```json
{
  "mcp": {
    "reconmap": {
      "type": "remote",
      "url": "http://localhost:5520/mcp",
      "oauth": { "clientId": "mcp-client" }
    }
  }
}
```

### Clients without OAuth support

Send an [API token](api-tokens.md) instead. With the MCP Inspector, add a custom `Authorization` header with the value `Bearer <your-api-token>`. AI clients usually accept a header, for example:

```json
{
  "mcpServers": {
    "reconmap": {
      "url": "http://localhost:5520/mcp",
      "headers": { "Authorization": "Bearer <your-api-token>" }
    }
  }
}
```

If your client only supports `stdio` commands, you need a small proxy that forwards them to the HTTP endpoint. Check your client's documentation.

## Authentication and authorization

Every request to `/mcp` must carry `Authorization: Bearer <token>`. Two types of token are accepted, the same ones as the REST API:

- A **[Reconmap API token](api-tokens.md)** (created under **Settings > Integrations > API tokens**). Tokens with the `read-only` scope are fine here because the server only exposes read operations.
- A **Keycloak access token** (JWT) for the Reconmap realm, normally obtained through the OAuth flow described below.

Requests without a valid token get `401 Unauthorized`.

### Permissions

Access follows the same rules as the REST API:

- Administrators and superusers can read everything.
- Users and clients only see data in projects they are a member of. Lists of projects, tasks and findings are filtered accordingly, and reading a single project is checked against the OPA policy (`policy/authz.rego`).
- Runners are infrastructure data and are only available to administrators and superusers.
- A denied call fails with `Access denied.`

The server needs the same configuration as the API (`Keycloak`, `Opa`, `Redis` and database settings in `appsettings.json`), and browser access is limited to the origins in `Cors:AllowedOrigins`.

## OAuth configuration

The server implements the OAuth discovery part of the [MCP authorization specification](https://modelcontextprotocol.io/specification/2025-11-25/basic/authorization), with Keycloak as the authorization server:

1. A client calls `/mcp` without a token and gets `401` with `WWW-Authenticate: Bearer resource_metadata="…/.well-known/oauth-protected-resource/mcp"`.
2. The client reads that document (served by the MCP server), which lists the Keycloak realm (`Keycloak:ValidIssuer`) as the authorization server.
3. The client reads the Keycloak metadata, uses its client ID (`mcp-client`, see below), sends the user to the Keycloak login page (authorization code with PKCE), and receives an access token.
4. The client calls `/mcp` again with `Authorization: Bearer <access token>`.

The MCP Inspector and other OAuth-capable clients do all of this by themselves: just connect without any header and sign in when the browser opens. Users sign in with their normal Reconmap account and get that account's permissions.

The settings involved are:

- `Keycloak:ValidIssuer` must be an issuer URL the client can reach, for example `http://localhost:8080/realms/reconmap`.
- `Mcp:PublicUrl` (optional) is the public URL of the MCP endpoint, for example `https://mcp.example.com/mcp`. By default it is derived from the request, which is wrong behind a reverse proxy that changes the host or scheme.
- `Mcp:AllowedOrigins` lists the browser origins allowed to call the MCP server (CORS). Browser-based clients run the OAuth discovery from the browser, so their origin must be listed. `Cors:AllowedOrigins` and the MCP Inspector defaults (`http://localhost:6274`, `http://127.0.0.1:6274`) are always included.
- Keycloak rejects anonymous dynamic client registration by default (the *Trusted Hosts* policy answers `Host not trusted`), so clients cannot register themselves. Use the pre-registered public client **`mcp-client`** instead: in the MCP Inspector open the OAuth settings and set **Client ID** to `mcp-client` (no secret). It requires PKCE and allows the redirect URIs of the MCP Inspector (`http://localhost:6274` and `http://127.0.0.1:6274`) VS Code and OpenCode. Add the redirect URI of any other client to it in Keycloak (Clients → `mcp-client`). The client is part of `infra/keycloak/realm.json`, which is only imported into a new realm: on an existing installation, create an equivalent public client by hand (standard flow on, PKCE method `S256`, the redirect URIs above, default client scopes `roles`, `profile` and `email`; some clients such as OpenCode also request `offline_access`, so keep that scope on the client and give users the `offline_access` realm role, otherwise the login fails with `Offline tokens not allowed for the user or client`).
