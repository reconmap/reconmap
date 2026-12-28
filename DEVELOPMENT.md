# Development Guide for Reconmap

Welcome! This guide helps you set up and contribute to the Reconmap ecosystem.

## Prerequisites

- **Go 1.27+**: Required for building CLI tools.
- **Docker & Docker Compose**: For local stack orchestration.
- **Node.js 24+**: If you're working on the dashboard.
- **.NET 10**: If you're working on the API.

## Project Structure

- `src/`: Application source code.
    - `api/`: The C# REST API (.NET 10).
    - `dashboard/`: The React web frontend.
    - `runner/`: The `reconmapd` runner (Go).
    - `cli/`: The `rmap` CLI (Go).
    - `shared-lib/`: Common libraries for CLI tools (Go).
- `data/`: Data-related files and seed data.
    - `imports/`: Seed data for fresh installations.
    - `model-definitions/`: Database and model definitions.
- `docs/`: Product documentation (Zensical).
- `infra/`: Infrastructure files (K8s, Docker).

## Local Stack Setup

Use Docker Compose to run the entire Reconmap stack:

```bash
docker compose up -d
```

### Secrets Management

All environment variables and secrets are centralized in a single `.env` file at the root. Both C# API and Go runner applications, as well as database and infrastructure containers, automatically read these values dynamically at runtime:

- **Modifying Secrets**:
  Simply edit the `.env` file at the root and restart the docker stack to pick up new secrets.
  *(Note: If you rotate database or Keycloak credentials, you must recreate the database volumes using `docker compose down -v` and `docker compose up -d` to re-initialize them).*

This starts the production-grade baseline:
- `postgres`: Database.
- `redis`: Cache and key-value store.
- `rabbitmq`: Message queue for integrations and async tasks.
- `keycloak`: Identity Provider (8080).
- `ngapi`: C# REST API (5510).
- `dashboard`: React Frontend (5500).

### Compose Files

- **`compose.yaml`**: The production-ready baseline. It uses prebuilt registry images and exposes no debugging or management features. Only the dashboard (5500), REST API (5510), MCP server (5520) and Keycloak (8080) are published on the host. Postgres, Redis, RabbitMQ, RustFS and OPA are reachable only on the compose network.
- **`compose.dev.yaml`**: Development overrides, applied on top of the baseline:

  ```bash
  docker compose -f compose.yaml -f compose.dev.yaml up -d
  ```

  - Runs `keycloak` with relaxed hostname checks and hostname debugging.
  - Enables the `rustfs` console on port `9001`.
  - Publishes Postgres (5432), Redis (6379), RabbitMQ (5672), RustFS (9000, 9001) and OPA (8181) on `127.0.0.1` only, so the API can run on the host with `appsettings.Development.json`.

## CLI Development

From the repository root, `make build` builds all Go tools (`rmap`, `reconmapd`) and `make tests` runs every test suite. Run `make help` for the full list. Each module also has its own Makefile, for example `make -C src/cli tests`; they share `mk/golang.mk`.

## Documentation

We use [Zensical](https://zensical.org) for our documentation. To run locally:

```bash
cd docs
pip install -r requirements.txt
zensical serve
```

## Contributing

1. **Fork and Clone**: Start by forking the relevant repository.
2. **Branching**: Use descriptive branch names like `feat/new-command` or `fix/auth-issue`.
3. **Tests**: Ensure your changes pass existing tests. Add new tests where applicable.
4. **Pull Requests**: Submit a PR to the main repository.

For more details, see our [Contributing Guidelines](https://github.com/reconmap/.github/blob/main/CONTRIBUTING.md).
