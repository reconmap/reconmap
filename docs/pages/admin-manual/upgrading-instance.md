---
title: Upgrading a Reconmap instance
parent: Admin manual
---

### Incremental upgrade

This is the upgrade path on instances where you have data and you want to preserve it (99% of the cases).

Run the following commands on the directory where you have your `docker-compose.yml`.

```shell
docker-compose pull # Download latest version of the docker images
docker-compose down # Stop and remove any containers
docker-compose up -d # Build containers and start them
```

### Destructive upgrade

**CAUTION:** This method will destroy all existing data. Do not proceed with these instructions unless you don't mind losing everything that exists in the Reconmap database.

```shell
docker-compose pull # Download latest version of the docker images
docker-compose down -v # Stop and remove any containers and volumes
docker-compose up -d # Build containers and start them
```

### Vault removal

The project credential vault has been removed. Its `vault` table is no longer used by the API. Copy any credentials you still need into a password manager before upgrading, then drop the table:

```sql
DROP TABLE IF EXISTS vault;
```

Data exports that still contain a `vault` section can be imported: that section is skipped.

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
