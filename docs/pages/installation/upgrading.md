---
title: Upgrade Reconmap
---

Read the [changelog](https://github.com/reconmap/reconmap/blob/main/CHANGELOG.md) and the [version-specific steps](#version-specific-steps) before upgrading, and take a backup.

## Incremental upgrade

This is the upgrade path on instances where you have data and you want to preserve it (99% of the cases).

Run the following commands on the directory where you have your `compose.yaml`.

```shell
docker compose pull # Download latest version of the docker images
docker compose down # Stop and remove any containers
docker compose up -d # Build containers and start them
```

## Destructive upgrade

**CAUTION:** This method will destroy all existing data. Do not proceed with these instructions unless you don't mind losing everything that exists in the Reconmap database.

```shell
docker compose pull # Download latest version of the docker images
docker compose down -v # Stop and remove any containers and volumes
docker compose up -d # Build containers and start them
```

## Version-specific steps

Existing installations need these steps when they upgrade past the change described in each section. New installations do not need them. See also [Migrate user identity to Keycloak](upgrading-user-identity.md) and, for major PostgreSQL versions, [Database](../administration/configuration/database.md).

### Vault removal

The project credential vault has been removed. Its `vault` table is no longer used by the API. Copy any credentials you still need into a password manager before upgrading, then drop the table:

```sql
DROP TABLE IF EXISTS vault;
```

Data exports that still contain a `vault` section can be imported: that section is skipped.

### Job leasing

Runners now get their work from a queue of jobs. When you upgrade to the first version that has it:

1. Stop all runners and upgrade them together with the API and the `opa` image. An older runner cannot run scans any more, but it would still run recurring schedules, which the API now queues too, so those commands would run twice.
2. Create the `job` table before starting the API:

```sql
CREATE TABLE job
(
    id                  SERIAL PRIMARY KEY,
    status              VARCHAR(20)   NOT NULL DEFAULT 'queued',
    project_id          UUID          NULL,
    command_id          VARCHAR(100)  NULL,
    command_usage_id    VARCHAR(100)  NULL,
    command_line        VARCHAR(1000) NULL,
    repository_id       UUID          NULL,
    scan_run_task_id    INT           NULL,
    command_schedule_id INT           NULL,
    scheduled_for       TIMESTAMPTZ   NULL,
    retry_of_id         INT           NULL UNIQUE,
    runner_id           INT           NULL,
    lease_expires_at    TIMESTAMPTZ   NULL,
    error               TEXT          NULL,
    created_at          TIMESTAMPTZ   NOT NULL DEFAULT CURRENT_TIMESTAMP,
    started_at          TIMESTAMPTZ   NULL,
    finished_at         TIMESTAMPTZ   NULL,
    UNIQUE (command_schedule_id, scheduled_for),
    FOREIGN KEY (project_id) REFERENCES project(id) ON DELETE CASCADE,
    FOREIGN KEY (scan_run_task_id) REFERENCES scan_run_task(id) ON DELETE CASCADE,
    FOREIGN KEY (command_schedule_id) REFERENCES command_schedule(id) ON DELETE SET NULL,
    FOREIGN KEY (retry_of_id) REFERENCES job(id) ON DELETE SET NULL,
    FOREIGN KEY (runner_id) REFERENCES runner(id) ON DELETE SET NULL
);
CREATE INDEX job_status_idx ON job (status);
CREATE INDEX job_runner_id_idx ON job (runner_id);
```

If you create it as the `postgres` user, also give it to the user the API connects with: `ALTER TABLE job OWNER TO <POSTGRES_RECONMAP_USER>;`.

3. If the API is behind a reverse proxy, allow WebSocket upgrades on `/api/runners/channel`. Runners [connect to it](../administration/runners/index.md#connection-to-the-api) to get their jobs.
4. Upgrade the dashboard at the same time, and reload open tabs: the browser terminal uses a new protocol.
5. Check your recurring schedules. Cron expressions are now evaluated in UTC instead of the runner's time zone, and `@every` expressions are no longer supported: the API logs a warning for each schedule it cannot run.

One-off commands that were waiting for a runner are queued as jobs automatically.

### AI usage table

New installations create the `ai_usage` table automatically. The database initialisation script only runs on an empty database, so existing installations must create it once:

```sql
CREATE TABLE ai_usage
(
    id             SERIAL PRIMARY KEY,
    created_at     TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    provider       VARCHAR(50) NOT NULL,
    model          VARCHAR(200) NOT NULL,
    feature        VARCHAR(50) NOT NULL,
    project_id     UUID NULL,
    user_id        INTEGER NULL,
    input_tokens   BIGINT NOT NULL DEFAULT 0,
    output_tokens  BIGINT NOT NULL DEFAULT 0,
    latency_ms     BIGINT NOT NULL DEFAULT 0,
    success        BOOLEAN NOT NULL DEFAULT TRUE,
    estimated_cost NUMERIC(14, 6) NOT NULL DEFAULT 0
);

CREATE INDEX ai_usage_created_at_idx ON ai_usage (created_at);
```

Until the table exists, AI calls keep working (recording failures are logged as warnings) but the usage page cannot load.

### Keycloak 26.8.2 and later

From Keycloak 26.8.2 the Admin REST API only accepts tokens that carry the `kc-admin-api` client scope, which adds the Admin API audience to the token. Without it, the Reconmap API cannot create runners or read user details, and its logs show `HTTP 401 Unauthorized` errors from Keycloak calls such as `PostClients` or `GetUsersByUserId`.

New installations get the scope from the bundled realm. Keycloak only imports the realm the first time it starts, so on an existing installation assign the scope to `api-client` once. Keycloak's own upgrade creates the `kc-admin-api` scope in every realm.

In the Keycloak admin console, open the `reconmap` realm, go to **Clients** > `api-client` > **Client scopes** > **Add client scope**, select `kc-admin-api` and add it as **Default**.

Or, from the directory with your `compose.yaml`:

```shell
docker compose exec keycloak sh -c '
  KCADM=/opt/keycloak/bin/kcadm.sh
  $KCADM config credentials --server http://localhost:8080 --realm master \
    --user "$KC_BOOTSTRAP_ADMIN_USERNAME" --password "$KC_BOOTSTRAP_ADMIN_PASSWORD"
  CLIENT=$($KCADM get clients -r reconmap -q clientId=api-client --fields id --format csv --noquotes)
  SCOPE=$($KCADM get client-scopes -r reconmap --fields id,name --format csv --noquotes | grep ",kc-admin-api$" | cut -d, -f1)
  $KCADM update clients/$CLIENT/default-client-scopes/$SCOPE -r reconmap
'
```

The change applies to the next token the API requests; the API does not need a restart.

### Login brute-force protection

New installations get [login brute-force protection](../administration/security/server-hardening.md#login-brute-force-protection) from the bundled realm. Keycloak only imports the realm the first time it starts, so on an existing installation apply it once.

In the Keycloak admin console, open the `reconmap` realm and:

1. In **Realm settings** > **Security defenses** > **Brute force detection**, choose **Lockout temporarily**, and set **Max login failures** to `5`, **Wait increment** to 1 minute, **Max wait** to 15 minutes and **Failure reset time** to 12 hours.
2. In **Realm settings** > **Events** > **User events settings**, add the `LOGIN_ERROR` event type.
3. In **Clients** > `dashboard` > **Settings** > **Capability config**, untick **Direct access grants**.

Or, from the directory with your `compose.yaml`:

```shell
docker compose exec keycloak sh -c '
  KCADM=/opt/keycloak/bin/kcadm.sh
  $KCADM config credentials --server http://localhost:8080 --realm master \
    --user "$KC_BOOTSTRAP_ADMIN_USERNAME" --password "$KC_BOOTSTRAP_ADMIN_PASSWORD"
  $KCADM update realms/reconmap -s bruteForceProtected=true -s permanentLockout=false \
    -s failureFactor=5 -s waitIncrementSeconds=60 -s maxFailureWaitSeconds=900 \
    -s minimumQuickLoginWaitSeconds=60 -s quickLoginCheckMilliSeconds=1000 -s maxDeltaTimeSeconds=43200 \
    -s eventsEnabled=true -s "enabledEventTypes=[\"LOGIN\",\"LOGIN_ERROR\"]"
  CLIENT=$($KCADM get clients -r reconmap -q clientId=dashboard --fields id --format csv --noquotes)
  $KCADM update clients/$CLIENT -r reconmap -s directAccessGrantsEnabled=false
'
```
