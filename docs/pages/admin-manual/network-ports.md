---
title: Network ports
parent: Admin manual
---

The docker images provided by Reconmap use the ports described below by default. These are all above 1024 (non-privileged) to ensure they can be run as non-root.

| Vendor   | Application                   | Port | Published by `compose.yaml` |
| -------- | ----------------------------- | ---- | --------------------------- |
| Reconmap | Web client                    | 5500 | Yes |
| Reconmap | Rest API (and notifications)  | 5510 | Yes |
| Reconmap | MCP server                    | 5520 | Yes |
| Reconmap | Runner                        | 10000 | No |
| Keycloak | Identity Provider             | 8080 | Yes |
| RabbitMQ | Message Queue                 | 5672 | No |
| Rustfs   | Object Storage (API & console) | 9000 & 9001 | No |
| Redis    | Redis Cache                   | 6379 | No |
| PostgreSQL | Database                    | 5432 | No |
| OPA      | Policy engine                 | 8181 | No |

Only the ports users and clients connect to (web client, REST API, MCP server and Keycloak) are published on the host. The database, cache, message queue, object storage and policy engine are reachable only by the other containers, on the compose network, by service name (`postgres`, `redis`, `rabbitmq`, `rustfs`, `opa`).

Do not publish those internal ports on a server. Docker writes its own iptables rules for published ports, so a host firewall such as `ufw` or `firewalld` does not block them. PostgreSQL, Redis, RabbitMQ, RustFS and especially OPA, which has no authentication, would be reachable from the network.

To reach an internal service as an administrator, use the container itself:

```shell
docker compose exec postgres psql -U postgres
docker compose exec redis redis-cli
```

or an SSH tunnel to a loopback-only port. For local development, `compose.dev.yaml` publishes the internal services on `127.0.0.1` only:

```shell
docker compose -f compose.yaml -f compose.dev.yaml up -d
```

In production, put the published services behind a reverse proxy that terminates TLS, so only ports 80 and 443 need to be open on your firewall.
