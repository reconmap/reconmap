---
title: OpenAPI document
---

How the [REST API](../integrations/rest-api.md) reference is generated, and what to update when you add an endpoint.

The document is generated at runtime by `Microsoft.AspNetCore.OpenApi`, and the API docs page is served by the `Swashbuckle.AspNetCore.SwaggerUI` package. The relevant files in `src/server/Api/` are:

- `Extensions/OpenApiExtensions.cs`: document title, description, version, license, security scheme and API docs options.
- `Infrastructure/OpenApi/ApiTagCatalog.cs`: the group (tag) each controller belongs to, the group descriptions, the nouns used in summaries, and summaries for actions whose method name does not describe them.
- `Infrastructure/OpenApi/OperationConventionsTransformer.cs`: builds summaries from the HTTP method and route (`GET /api/projects` → *List projects*, `PATCH /api/projects/{id}` → *Partially update project*), sets operation ids and security requirements.
- `wwwroot/api-docs/`: the Reconmap stylesheet and logo used by the API docs.

When you add a controller, add it to `ApiTagCatalog` (a unit test fails if its group has no description). To give an operation a better summary than the generated one, add `[EndpointSummary("...")]` to the action or an entry in `ApiTagCatalog.SummaryOverrides`; `[EndpointDescription("...")]` adds a longer description.
