using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Reconmap.Api.Infrastructure.OpenApi;

/// <summary>
/// Gives every operation a readable section (tag), summary, stable operation id,
/// and the security requirement and error responses it actually has.
/// </summary>
public sealed partial class OperationConventionsTransformer : IOpenApiOperationTransformer
{
    public const string SecuritySchemeName = "bearerAuth";

    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        if (context.Description.ActionDescriptor is not ControllerActionDescriptor action)
            return Task.CompletedTask;

        var resource = ApiTagCatalog.Resolve(action.ControllerName);

        operation.Tags = new HashSet<OpenApiTagReference> { new(resource.Tag, context.Document) };
        operation.OperationId ??= $"{action.ControllerName}_{action.ActionName}";

        if (string.IsNullOrWhiteSpace(operation.Summary))
        {
            operation.Summary = BuildSummary(action, resource, context.Description.HttpMethod,
                context.Description.RelativePath ?? string.Empty);
        }

        var metadata = action.EndpointMetadata;
        if (metadata.OfType<IAllowAnonymous>().Any())
        {
            operation.Security = [];
        }
        else
        {
            operation.Security =
            [
                new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference(SecuritySchemeName, context.Document)] = []
                }
            ];
            operation.Responses ??= new OpenApiResponses();
            operation.Responses.TryAdd("401", new OpenApiResponse
                { Description = "Missing, invalid or expired access token." });
            operation.Responses.TryAdd("403", new OpenApiResponse
                { Description = "The token is valid but its user or scope is not allowed to perform this operation." });
        }

        if (action.MethodInfo.GetCustomAttribute<ObsoleteAttribute>() is not null)
            operation.Deprecated = true;

        return Task.CompletedTask;
    }

    internal static string BuildSummary(ControllerActionDescriptor action, ApiResource resource, string? httpMethod,
        string relativePath)
    {
        if (ApiTagCatalog.SummaryOverrides.TryGetValue($"{action.ControllerName}.{action.ActionName}", out var summary))
            return summary;

        var segments = relativePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var endsWithParameter = segments.Length > 0 && segments[^1].StartsWith('{');
        var lastLiteral = segments.LastOrDefault(s => !s.StartsWith('{')) ?? string.Empty;

        // Nouns come from the controller unless the action lives on a sub-resource
        // of it (e.g. /api/system/custom-fields or /api/reports/templates).
        var (singular, plural) = lastLiteral.Equals(ControllerRouteLiteral(action), StringComparison.OrdinalIgnoreCase)
            ? (resource.Singular, resource.Plural)
            : (Singularize(Humanize(lastLiteral)), Humanize(lastLiteral));

        if (!GenericActionNames.Contains(action.ActionName))
        {
            var words = Humanize(action.ActionName);
            return words.Contains(' ') ? Capitalize(words) : $"{Capitalize(words)} {singular}";
        }

        return (httpMethod?.ToUpperInvariant(), endsWithParameter) switch
        {
            ("GET", false) => $"List {plural}",
            ("GET", true) => $"Get {singular}",
            ("POST", _) when action.ActionName.EndsWith("Many") => $"Create {plural}",
            ("POST", _) => $"Create {singular}",
            ("PUT", _) => $"Update {singular}",
            ("PATCH", true) => $"Partially update {singular}",
            ("PATCH", false) => $"Update multiple {plural}",
            ("DELETE", true) => $"Delete {singular}",
            ("DELETE", false) => $"Delete multiple {plural}",
            _ => Capitalize(Humanize(action.ActionName))
        };
    }

    private static readonly HashSet<string> GenericActionNames =
    [
        "Get", "GetAll", "GetMany", "GetOne",
        "Create", "CreateOne", "CreateMany",
        "UpdateOne", "PatchOne", "PatchMany",
        "DeleteOne", "DeleteMany"
    ];

    private static string ControllerRouteLiteral(ControllerActionDescriptor action)
    {
        var template = action.ControllerTypeInfo.GetCustomAttribute<RouteAttribute>()?.Template ?? string.Empty;
        template = template.Replace("[controller]", action.ControllerName, StringComparison.OrdinalIgnoreCase);
        return template.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .LastOrDefault(s => !s.StartsWith('{')) ?? string.Empty;
    }

    /// <summary>"GetCloneCredentials" → "get clone credentials", "custom-fields" → "custom fields".</summary>
    internal static string Humanize(string value) =>
        WordBoundary().Replace(value, " $1").Replace('-', ' ').Replace('_', ' ').Trim().ToLowerInvariant();

    internal static string Singularize(string phrase)
    {
        if (phrase.EndsWith("ies")) return phrase[..^3] + "y";
        if (phrase.EndsWith("ss") || !phrase.EndsWith('s')) return phrase;
        return phrase[..^1];
    }

    private static string Capitalize(string value) =>
        value.Length == 0 ? value : char.ToUpperInvariant(value[0]) + value[1..];

    [GeneratedRegex("(?<=[a-z0-9])([A-Z])")]
    private static partial Regex WordBoundary();
}
