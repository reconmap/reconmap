using Reconmap.Api.Domain.Entities;

namespace Reconmap.Api.Common.Extensions;

public static class HttpContextExtensions
{
    public static User? GetCurrentUser(this HttpContext context)
    {
        return context.Items["DbUser"] as User;
    }

    /// <summary>True for Keycloak client-credentials callers, i.e. runners and other machine clients.</summary>
    public static bool IsServiceAccount(this HttpContext context)
    {
        var username = context.User.FindFirst("preferred_username")?.Value;
        return !string.IsNullOrEmpty(username) && username.StartsWith("service-account-", StringComparison.Ordinal);
    }
}