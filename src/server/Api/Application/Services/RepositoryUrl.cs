using System.Text.RegularExpressions;

namespace Reconmap.Api.Application.Services;

/// <summary>
/// Validation and helpers for git remote URLs (https or scp-like ssh).
/// </summary>
public static partial class RepositoryUrl
{
    [GeneratedRegex(@"^(?:ssh://)?[A-Za-z0-9._-]+@(?<host>[A-Za-z0-9.-]+)(?::\d+)?[:/](?<path>[A-Za-z0-9._~/-]+?)(?:\.git)?/?$")]
    private static partial Regex SshPattern();

    /// <summary>
    /// Returns an error message if the URL is not an acceptable clone URL, otherwise null.
    /// Credentials embedded in the URL are refused: they belong in the token field.
    /// </summary>
    public static string? Validate(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return "A repository URL is required.";
        url = url.Trim();
        if (url.Length > 500) return "The repository URL is too long.";
        if (url.StartsWith('-')) return "Invalid repository URL.";

        if (url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
            url.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Host))
                return "Invalid repository URL.";
            if (!string.IsNullOrEmpty(uri.UserInfo))
                return "Do not put credentials in the URL; use the token field instead.";
            if (uri.AbsolutePath.Trim('/').Length == 0)
                return "The repository URL has no path.";
            return null;
        }

        return SshPattern().IsMatch(url) ? null : "Use an https:// or git@host:path repository URL.";
    }

    public static string InferProvider(string url)
    {
        var host = Host(url)?.ToLowerInvariant() ?? string.Empty;
        if (host.Contains("github")) return "github";
        if (host.Contains("gitlab")) return "gitlab";
        if (host.Contains("bitbucket")) return "bitbucket";
        if (host.Contains("dev.azure.com") || host.Contains("visualstudio.com")) return "azure";
        return "generic";
    }

    /// <summary>Default display name: the last path segment without .git.</summary>
    public static string DefaultName(string url)
    {
        var path = Path(url) ?? url;
        var last = path.TrimEnd('/').Split('/').LastOrDefault() ?? url;
        return last.EndsWith(".git", StringComparison.OrdinalIgnoreCase) ? last[..^4] : last;
    }

    /// <summary>
    /// A browsable link to a file at a commit, for providers whose URL layout is known; null otherwise.
    /// </summary>
    public static string? FileLink(string url, string provider, string? commit, string filePath, int? line)
    {
        if (string.IsNullOrEmpty(commit)) return null;
        var host = Host(url);
        var path = Path(url);
        if (host == null || path == null) return null;

        var basePath = path.Trim('/');
        if (basePath.EndsWith(".git", StringComparison.OrdinalIgnoreCase)) basePath = basePath[..^4];
        // Only relative paths can be mapped onto the repository; absolute ones point into the runner's clone dir.
        if (filePath.Contains("://") || filePath.StartsWith('/')) return null;
        var file = filePath.StartsWith("./") ? filePath[2..] : filePath;
        if (file.Length == 0 || file.Split('/').Contains("..")) return null;

        var link = provider switch
        {
            "github" => $"https://{host}/{basePath}/blob/{commit}/{file}",
            "gitlab" => $"https://{host}/{basePath}/-/blob/{commit}/{file}",
            "bitbucket" => $"https://{host}/{basePath}/src/{commit}/{file}",
            _ => null
        };
        if (link == null) return null;
        if (line is > 0)
            link += provider == "bitbucket" ? $"#lines-{line}" : $"#L{line}";
        return link;
    }

    private static string? Host(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" or "ssh")
            return uri.Host;
        var m = SshPattern().Match(url);
        return m.Success ? m.Groups["host"].Value : null;
    }

    private static string? Path(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
            return uri.AbsolutePath;
        var m = SshPattern().Match(url);
        return m.Success ? m.Groups["path"].Value : null;
    }
}
