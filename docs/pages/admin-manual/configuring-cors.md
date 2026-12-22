---
title: Configuring CORS
parent: Admin manual
---

The Cross-Origin Resource Sharing ([CORS](https://developer.mozilla.org/en-US/docs/Web/HTTP/CORS)) settings are part of the API configuration. By default the API accepts browser requests from `http://localhost:5500` and `http://127.0.0.1:5500`. If you serve the dashboard from another address, add its origin (scheme, host and port, without a path) to `Cors:AllowedOrigins`.

### Using environment variables

With Docker Compose, add one variable per origin to the `environment` section of the `ngapi` service in `compose.yaml`, numbered from 0:

```yaml
      - Cors__AllowedOrigins__0=https://reconmap.example.com
```

Each variable replaces the default origin with the same number.

### Using appsettings.json

Alternatively, edit the `appsettings.json` of the API (`/app/appsettings.json` in the API image; mount your own copy to override it):

```json
{
  "Cors": {
    "AllowedOrigins": ["https://reconmap.example.com"]
  }
}
```

Restart the API after changing the origins. List every origin explicitly: the `*` wildcard cannot be used, because the API allows requests with credentials.
