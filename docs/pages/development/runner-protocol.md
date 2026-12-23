---
title: Runner protocol
---

`reconmapd` exchanges [protobuf](https://protobuf.dev/) messages over two WebSocket connections. Each binary frame holds one message.

| Connection | Endpoint | Opened by | Schema |
|---|---|---|---|
| Runner channel | `/api/runners/channel` on the API | The runner | `src/proto/reconmap/runner/v1/channel.proto` |
| Browser terminal | `/term` on the runner | The dashboard | `src/proto/reconmap/runner/v1/terminal.proto` |

File uploads, command usage lookups and repository credentials use the REST API.

## Runner channel

The runner authenticates with its Keycloak access token in the `Authorization` header of the upgrade request. Only service accounts of registered runners are accepted, and each one can only act as itself.

The runner sends a `RunnerMessage` with a `request_id`, and the API answers with a `ServerMessage` that carries the same id:

| Request | Answers |
|---|---|
| `boot`, once per runner process | `ack` |
| `ping`, every 30 seconds | `ack` |
| `claim_job` | `job` or `no_job` |
| `renew_lease` | `ack`, or `job_lost` when the runner must stop the job |
| `job_result` | `ack` or `job_lost` |

Any request can also be answered with `error`. The runner tries again later.

The API sends one message on its own, with `request_id` 0: `job_available`, when a job is queued. Jobs can be queued by any API instance or by the MCP server, so `JobQueuedInterceptor` detects them when they are saved and publishes a signal on Redis, which every API instance forwards to its runners.

When the access token expires or the API stops, the API closes the connection with status 1001, without carrying out any further request. It accepts messages of up to 1 MiB.

## Browser terminal

The dashboard asks for the `reconmap-terminal.v2` subprotocol. See [Terminal security](../administration/runners/terminal-security.md) for how it authenticates.

## Changing the messages

Edit the `.proto` files, then regenerate the code with Docker running:

```shell
make proto
```

Commit the generated files with the schema; do not edit them by hand. They are in:

- `src/runner/internal/protocol` (Go)
- `src/server/Api/Infrastructure/Runners/Protocol` (C#)
- `src/dashboard/src/services/runner/protocol` (TypeScript, terminal only)

Runners and the API may run different versions for a while, so only make compatible changes: add fields with new numbers, and never reuse or renumber existing ones. If the terminal messages must change in an incompatible way, change the version of the subprotocol in the runner (`terminalSubprotocol`) and in the dashboard (`TERMINAL_SUBPROTOCOL`).

`src/proto/Dockerfile` pins the generators. The version of `protoc` must match the `Google.Protobuf` package of the API: `protoc` 37.x needs `Google.Protobuf` 3.37.x or later.
