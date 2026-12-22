---
title: Configuring logging settings
parent: Admin manual
---

The Reconmap API writes its log messages to the console (standard output) using [Serilog](https://serilog.net/). In production, each message is a JSON object on its own line. There are no built-in file or remote log destinations.

### Viewing the logs

```shell
docker compose logs -f ngapi
```

### Changing the log level

The settings are under `Serilog` in the API's `appsettings.Production.json` (`/app/appsettings.Production.json` in the API image). The default level is `Warning`. To see more detail, mount your own copy of the file with a lower level, such as `Information` or `Debug`, and restart the API:

```json
{
  "Serilog": {
    "MinimumLevel": {
      "Default": "Information",
      "Override": {
        "Microsoft": "Warning"
      }
    }
  }
}
```

Keep the rest of the `Serilog` section, including `WriteTo`, as it is in the original file. Otherwise nothing is logged.

### Sending logs to a central server

Collect the container output with a [Docker logging driver](https://docs.docker.com/engine/logging/configure/) or a log shipper. For example, to send the API logs to a Graylog server with a GELF UDP input, add this to the `ngapi` service in `compose.yaml`:

```yaml
    logging:
      driver: gelf
      options:
        gelf-address: "udp://graylog.example.com:12201"
```

![Graylog log management](/images/integrations/graylog.png)
