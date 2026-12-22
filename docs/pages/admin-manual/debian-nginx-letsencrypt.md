---
title: Installing on Debian, Nginx and Letsencrypt
parent: Admin manual
---

This document provides instructions on how to install Reconmap in a Debian box. Instructions for other Linux distributions will be different but similar.

Assumptions:

- The box has nothing installed.
- You have sudo or root access to install all required elements.
- Your team is small and escalability is not a concern.

Objectives:

- Install Reconmap and all its dependencies
- Configure Nginx to serve Reconmap through HTTPS using Letsencrypt certificates

### Provision a box

Find a server where to install Reconmap. The hardware requirements vary depending on your use but the minimum and recommended can be found [here](hardware-requirements.md).

If your budget is limited but you want to run Reconmap and support the project, consider using the badge below, which gives this team a small commission when you deploy a droplet. Thanks!

[![DigitalOcean Referral Badge](https://web-platforms.sfo2.cdn.digitaloceanspaces.com/WWW/Badge%201.svg)](https://www.digitalocean.com/?refcode=44bd6d34b6ac&utm_campaign=Referral_Invite&utm_medium=Referral_Program&utm_source=badge)

### Install basic tools

```shell
sudo apt-get update

sudo apt-get install -y \
    ca-certificates \
    curl \
    wget
```

### Install Docker tools

```shell
sudo install -m 0755 -d /etc/apt/keyrings
sudo curl -fsSL https://download.docker.com/linux/debian/gpg -o /etc/apt/keyrings/docker.asc
sudo chmod a+r /etc/apt/keyrings/docker.asc

echo "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.asc] https://download.docker.com/linux/debian $(. /etc/os-release && echo "$VERSION_CODENAME") stable" \
  | sudo tee /etc/apt/sources.list.d/docker.list > /dev/null

sudo apt-get update
sudo apt-get install -y docker-ce docker-ce-cli containerd.io docker-compose-plugin
```

### Install nginx

```shell
sudo apt install -y nginx
sudo tee /etc/nginx/sites-enabled/default > /dev/null <<'EOF'
server {
    server_tokens off;
    server_name YOUR-SECURITY-COMPANY-DOMAIN.com;

    index index.html;

    location / {
        proxy_pass http://127.0.0.1:5500;
    }
}

server {
    server_tokens off;
    server_name auth.YOUR-SECURITY-COMPANY-DOMAIN.com;

    location / {
        proxy_pass http://127.0.0.1:8080;
        proxy_set_header    X-Forwarded-Host   $host;
        proxy_set_header    X-Forwarded-Server $host;
        proxy_set_header    X-Forwarded-For    $proxy_add_x_forwarded_for;
        proxy_set_header    X-Forwarded-Proto  $scheme;
        proxy_set_header    X-Real-IP          $remote_addr;
        proxy_set_header    Host               $host;
    }
}

server {
    server_tokens off;
    server_name api.YOUR-SECURITY-COMPANY-DOMAIN.com;

    # nginx rejects request bodies over 1m by default. Keep this at least as large as
    # Storage:Uploads:MaxFileSizeBytes x MaxFilesPerRequest (20MB x 10 by default); see "Attachment limits".
    client_max_body_size 201m;

    location / {
        proxy_pass http://127.0.0.1:5510;
        proxy_set_header    X-Forwarded-Host   $host;
        proxy_set_header    X-Forwarded-Server $host;
        proxy_set_header    X-Forwarded-For    $proxy_add_x_forwarded_for;
        proxy_set_header    X-Forwarded-Proto  $scheme;
        proxy_set_header    X-Real-IP          $remote_addr;
        proxy_set_header    Host               $host;
    }
}
EOF
```

### Install and configure Letsencrypt

```shell
sudo apt-get update
sudo apt-get install -y certbot
sudo apt-get install -y python3-certbot-nginx

sudo certbot -d "YOUR-SECURITY-COMPANY-DOMAIN.com,auth.YOUR-SECURITY-COMPANY-DOMAIN.com,api.YOUR-SECURITY-COMPANY-DOMAIN.com" --nginx --agree-tos --email support@YOUR-SECURITY-COMPANY-DOMAIN.com -n --redirect
```

### Prepare folder/files

```shell
mkdir reconmap && cd reconmap

wget https://raw.githubusercontent.com/reconmap/reconmap/main/compose.yaml
wget https://raw.githubusercontent.com/reconmap/reconmap/main/config-ui.json
wget https://raw.githubusercontent.com/reconmap/reconmap/main/.env
```

Make these changes before starting the services for the first time, because the databases and the Keycloak realm are only initialised once.

Changes to `.env`:

- Change all the passwords and secrets. See [Configuring secrets](configuring-secrets.md).

Changes to `compose.yaml`:

- In the `keycloak` service, set `VAR_DASHBOARD_URL` to `https://YOUR-SECURITY-COMPANY-DOMAIN.com`.
- In the `ngapi` service, add these variables to `environment`:

```yaml
      - Cors__AllowedOrigins__0=https://YOUR-SECURITY-COMPANY-DOMAIN.com
      - Keycloak__ValidIssuer=https://auth.YOUR-SECURITY-COMPANY-DOMAIN.com/realms/reconmap
```

Changes to `config-ui.json`:

- `reconmapApiUrl`: `https://api.YOUR-SECURITY-COMPANY-DOMAIN.com/api`
- `notificationsServiceUrl`: `wss://api.YOUR-SECURITY-COMPANY-DOMAIN.com/api`
- `keycloak.url`: `https://auth.YOUR-SECURITY-COMPANY-DOMAIN.com`

Email (SMTP) is configured later from the dashboard. See [Configuring SMTP settings](configuring-smtp-settings.md).

### Starting services

```shell
sudo docker compose up -d
sudo service nginx restart
```

## Installation verification

**Congratulations!** Your Reconmap instance should be up and running. To check it, open `https://YOUR-SECURITY-COMPANY-DOMAIN.com` in your browser and log in with the [default credentials](default-credentials.md). You should see the Reconmap dashboard. If something does not work, look at the container logs with `sudo docker compose logs`, or [open an issue](https://github.com/reconmap/reconmap/issues).
