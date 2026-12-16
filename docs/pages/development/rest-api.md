# REST API reference

The API publishes an OpenAPI 3.1 description of every endpoint and an interactive reference built on Swagger UI:

| What | URL |
|------|-----|
| Interactive reference | `http://<api-host>/swagger/` |
| OpenAPI document | `http://<api-host>/openapi/v1.json` |

In the dashboard, **Help & Support → API docs** opens the interactive reference.

Both are served in every environment, production included, and can be opened without logging in. Calling the operations themselves still needs a token.

## Authenticating

Operations with a lock icon need an `Authorization: Bearer <token>` header. Two kinds of tokens are accepted:

- **API tokens**: long-lived personal tokens for scripts, CI jobs and the CLI. Create one under **Integrations → API tokens** in the dashboard, or with `POST /api/user-api-tokens`. Tokens with the *read-only* scope can only call `GET` operations.
- **Keycloak access tokens**: the short-lived OIDC tokens the dashboard uses.

To try operations from the reference, click **Authorize**, paste a token and click **Try it out** on an operation. The token is kept in the browser's local storage until you log out of the reference, so it survives page reloads.

```bash
curl -H "Authorization: Bearer $RECONMAP_TOKEN" http://localhost:5510/api/projects
```

## Using the reference

- Endpoints are grouped by area (Projects, Findings, Commands…). Each group has a short description, and the groups are sorted alphabetically.
- **Filter by tag** at the top narrows the list to the groups whose name matches.
- Every operation has a summary and an operation id (for example `Projects_GetMany`). Operation ids are unique and stable, so the document can be fed to client generators such as `openapi-generator` or `NSwag`.
- Links to an operation can be shared: expanding one updates the page URL.
- Operations that need authentication document the `401` (missing or invalid token) and `403` (not allowed) responses.

## Generating a client

```bash
curl -o reconmap-openapi.json http://localhost:5510/openapi/v1.json
npx @openapitools/openapi-generator-cli generate -i reconmap-openapi.json -g typescript-fetch -o ./reconmap-client
```

## For contributors

The document is generated at runtime by `Microsoft.AspNetCore.OpenApi`, and the UI is served by `Swashbuckle.AspNetCore.SwaggerUI`. The relevant files in `src/server/Api/` are:

- `Extensions/OpenApiExtensions.cs`: document title, description, version, license, security scheme and Swagger UI options.
- `Infrastructure/OpenApi/ApiTagCatalog.cs`: the group (tag) each controller belongs to, the group descriptions, the nouns used in summaries, and summaries for actions whose method name does not describe them.
- `Infrastructure/OpenApi/OperationConventionsTransformer.cs`: builds summaries from the HTTP method and route (`GET /api/projects` → *List projects*, `PATCH /api/projects/{id}` → *Partially update project*), sets operation ids and security requirements.
- `wwwroot/swagger-ui/`: the Reconmap stylesheet and logo injected into Swagger UI.

When you add a controller, add it to `ApiTagCatalog` (a unit test fails if its group has no description). To give an operation a better summary than the generated one, add `[EndpointSummary("...")]` to the action or an entry in `ApiTagCatalog.SummaryOverrides`; `[EndpointDescription("...")]` adds a longer description.
