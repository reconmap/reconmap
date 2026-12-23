
# Reconmap runner

The Reconmap runner allows clients (such as the Web client) to launch commands remotely and open interactive browser terminals. 

This is a component of many in the [Reconmap's architecture](https://reconmap.org/development/architecture.html).

## Runtime requirements 

- Docker
- Make
- Linux/Macos operating system due to dependency on OS dependent syscalls

## Terminal security

The `/term` endpoint creates an interactive shell and is restricted to Keycloak
`dashboard` users with the `administrator` or `superuser` role. Configure
`validOrigins` to the exact dashboard origin (for example,
`https://reconmap.example.com`). The runner rejects missing or mismatched Origin
headers. Deploy the endpoint behind TLS in production and ensure the proxy
forwards `Sec-WebSocket-Protocol` unchanged.

Browser clients authenticate with the `reconmap-terminal.v2` WebSocket protocol
and a `bearer.<access-token>` protocol value. Query-string tokens are not
supported.

The dashboard access token must contain `dashboard` in `aud` and `azp`. For an
existing Keycloak realm, add an Audience protocol mapper to the `dashboard`
client with **Included Client Audience** set to `dashboard`, enable **Add to
access token**, then have users sign in again.

## How to run

```shell
RMAP_KEYCLOAK_HOSTNAME=http://localhost:8080 RMAP_RUNNER_CLIENT_ID=admin-cli RMAP_RUNNER_CLIENT_SECRET=******************** RMAP_REST_API_URL=http://localhost:5510/api VALID_ORIGINS=http://localhost:5500 ./reconmapd
```

## Authentication

The runner logs in to Keycloak with its client ID and secret, and renews its access token a minute before it expires, including while a long command is running. If Keycloak is unreachable, the runner keeps using the current token until it expires and retries on its next API call.

## Jobs

The runner keeps a WebSocket open to the API (`/api/runners/channel`) and exchanges protobuf messages on it; see [Runner protocol](../../docs/pages/development/runner-protocol.md). If the connection drops, it reconnects after 1 to 30 seconds.

The runner claims queued jobs from the API and runs up to `maxConcurrentJobs` (default 5) at a time. It renews each job's lease while the command runs. If the lease is lost, or the API is unreachable for a whole lease, it kills the command and the processes it started. On `SIGINT` or `SIGTERM` it ends its commands, reports their jobs as failed and exits; a second signal exits at once.

## Logging & Error Handling

The runner logs why a connection to the API failed or ended, including the HTTP status when the API refuses it (`401 Unauthorized` for an invalid token, `403 Forbidden` when no runner is registered with its client ID), and any request the API answers with an error.
