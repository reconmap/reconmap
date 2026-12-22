---
title: Server hardening
---

This document assumes you are securing Reconmap on a Debian server. Instructions for other Linux distributions will be different but very similar.

## Firewall

```shell
sudo debconf-set-selections <<EOF
iptables-persistent iptables-persistent/autosave_v4 boolean true
iptables-persistent iptables-persistent/autosave_v6 boolean true
EOF

sudo apt-get install -y iptables-persistent

sudo iptables -I DOCKER-USER -i eth0 ! -s 127.0.0.1 -p tcp --dport 8080 -j DROP
sudo iptables -I DOCKER-USER -i eth0 ! -s 127.0.0.1 -p tcp --dport 5500 -j DROP
sudo iptables -I DOCKER-USER -i eth0 ! -s 127.0.0.1 -p tcp --dport 5510 -j DROP
sudo iptables -I DOCKER-USER -i eth0 ! -s 127.0.0.1 -p tcp --dport 5520 -j DROP
sudo netfilter-persistent save
```

These rules block direct access from the network to the ports published by `compose.yaml` (dashboard, API, MCP server and Keycloak), so they can only be reached through a reverse proxy on the same server. Replace `eth0` with the name of your network interface. See [Network ports](../../installation/network-ports.md).

## Login brute-force protection

The bundled Keycloak realm (`reconmap`) has brute-force detection turned on. Each failed login against an account counts as a failure, and after **5 failures** the account is locked for 1 minute. Every further batch of 5 failures adds another minute, up to **15 minutes**. Failure counts reset 12 hours after the last failure or when the user logs in. Two attempts less than a second apart also lock the account for a minute. Lockouts are always temporary: a permanent lockout would let anyone lock the administrator out by guessing on purpose.

While an account is locked, Keycloak shows the same *Invalid username or password* error as for a wrong password, so an attacker cannot tell that the account is locked. An administrator can unlock a user early in the Keycloak admin console: open the `reconmap` realm, go to **Users**, open the user and turn off **Temporarily locked**.

Failed logins are recorded as `LOGIN_ERROR` events and written to the Keycloak container log, for example to feed `fail2ban` or your monitoring:

```shell
docker compose logs keycloak | grep LOGIN_ERROR
```

The `dashboard` client does not accept the password grant (*Direct access grants*), so passwords can only be submitted through the Keycloak login page.

To change the thresholds, go to **Realm settings** > **Security defenses** > **Brute force detection** in the `reconmap` realm.

This protects the `reconmap` realm only. The Keycloak admin console signs in to the `master` realm, which the bundled realm does not configure: turn on brute-force detection there the same way, and do not expose the admin console to the Internet.

Brute-force protection slows guessing down but does not stop it. Change the default `admin` password (see [Default credentials](../../installation/default-credentials.md)) and turn on [two-factor authentication](../users/two-factor-authentication.md).
