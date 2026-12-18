using System.Reflection;
using Microsoft.OpenApi;
using Reconmap.Api.Infrastructure.OpenApi;
using Swashbuckle.AspNetCore.SwaggerUI;

namespace Reconmap.Api.Extensions;

public static class SwaggerExtensions
{
    private const string DocumentName = "v1";
    private const string DocumentPath = "/openapi/" + DocumentName + ".json";

    private const string ApiDescription = """
        REST API behind the Reconmap dashboard, the `rmap` CLI and the `reconmapd` runner.
        Everything you can do in the dashboard is available here: manage projects, tasks, assets and findings,
        run security commands on runners, generate reports and administer the instance.

        ## Authentication

        Operations shown with a lock icon need an `Authorization: Bearer <token>` header.
        Two kinds of tokens are accepted:

        - **API tokens** – long-lived personal tokens, best for scripts, CI jobs and the CLI.
          Create one in the dashboard under *Integrations → API tokens* (or with `POST /api/user-api-tokens`).
          Tokens with the *read-only* scope can only call `GET` operations.
        - **Keycloak access tokens** – the short-lived OIDC tokens the dashboard uses.

        Click **Authorize** above, paste a token, and use *Try it out* on any operation.

        ## Conventions

        - Request and response bodies are JSON; enum values are camelCase strings.
        - Identifiers of projects, tasks, findings, reports and assets are UUIDs; most other resources use integers.
        - Unexpected errors are returned as [RFC 9457 problem details](https://www.rfc-editor.org/rfc/rfc9457).
        """;

    public static IServiceCollection AddSwaggerDocumentation(this IServiceCollection services)
    {
        services.AddOpenApi(DocumentName, options =>
        {
            options.AddOperationTransformer<OperationConventionsTransformer>();
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info = new OpenApiInfo
                {
                    Title = "Reconmap API",
                    Version = ApplicationVersion(),
                    Description = ApiDescription,
                    Contact = new OpenApiContact
                    {
                        Name = "Reconmap on GitHub",
                        Url = new Uri("https://github.com/reconmap/reconmap/issues")
                    },
                    License = new OpenApiLicense
                    {
                        Name = "MIT",
                        Url = new Uri("https://github.com/reconmap/reconmap/blob/main/LICENSE")
                    }
                };
                document.ExternalDocs = new OpenApiExternalDocs
                {
                    Description = "Reconmap documentation",
                    Url = new Uri("https://reconmap.com")
                };

                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes[OperationConventionsTransformer.SecuritySchemeName] =
                    new OpenApiSecurityScheme
                    {
                        Type = SecuritySchemeType.Http,
                        Scheme = "bearer",
                        Description = "A personal API token, or a Keycloak access token (JWT)."
                    };

                EnsureUniqueOperationIds(document);

                var usedTags = document.Paths?.Values
                    .SelectMany(path => path.Operations?.Values.AsEnumerable() ?? [])
                    .SelectMany(operation => operation.Tags ?? new HashSet<OpenApiTagReference>())
                    .Select(tag => tag.Name)
                    .OfType<string>()
                    .ToHashSet() ?? [];

                document.Tags = new HashSet<OpenApiTag>(usedTags
                    .Order(StringComparer.OrdinalIgnoreCase)
                    .Select(name => new OpenApiTag
                    {
                        Name = name,
                        Description = ApiTagCatalog.TagDescriptions.GetValueOrDefault(name)
                    }));

                return Task.CompletedTask;
            });
        });

        return services;
    }

    public static WebApplication UseSwaggerDocumentation(this WebApplication app)
    {
        app.MapOpenApi().AllowAnonymous();

        app.UseSwaggerUI(options =>
        {
            options.RoutePrefix = "docs";
            options.SwaggerEndpoint(DocumentPath, $"Reconmap API {DocumentName}");
            options.DocumentTitle = "Reconmap API reference";
            options.HeadContent = """
                <link rel="icon" type="image/svg+xml" href="/api-docs/logo.svg">
                """;
            options.InjectStylesheet("/api-docs/reconmap.css");

            options.DocExpansion(DocExpansion.None);
            options.DefaultModelsExpandDepth(0);
            options.DefaultModelExpandDepth(2);
            options.EnableDeepLinking();
            options.EnableFilter();
            options.DisplayOperationId();
            options.DisplayRequestDuration();
            options.EnablePersistAuthorization();
            options.EnableTryItOutByDefault();
            options.ShowCommonExtensions();
            options.ConfigObject.AdditionalItems["tagsSorter"] = "alpha";
        });

        return app;
    }

    /// <summary>
    /// Operation ids default to "Controller_Action"; overloaded action names would collide,
    /// which breaks client generators, so suffix the HTTP method on clashes.
    /// </summary>
    private static void EnsureUniqueOperationIds(OpenApiDocument document)
    {
        var operations = (document.Paths?.Values ?? Enumerable.Empty<IOpenApiPathItem>())
            .SelectMany(path => path.Operations ?? new Dictionary<HttpMethod, OpenApiOperation>())
            .Where(entry => entry.Value.OperationId is not null)
            .ToList();

        foreach (var clash in operations.GroupBy(entry => entry.Value.OperationId).Where(group => group.Count() > 1))
        {
            foreach (var (method, operation) in clash)
            {
                operation.OperationId = $"{operation.OperationId}_{method.Method.ToUpperInvariant()}";
            }
        }
    }

    private static string ApplicationVersion()
    {
        var version = Assembly.GetEntryAssembly()?
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;
        // Drop the "+<commit>" build metadata the SDK appends.
        return version?.Split('+')[0] ?? DocumentName;
    }
}
