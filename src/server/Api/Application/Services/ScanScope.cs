using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Reconmap.Api.Application.Commands;
using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;

namespace Reconmap.Api.Application.Services;

/// <summary>A command line that respects the project's scope, or the reason why it must not run.</summary>
public sealed record ScopedCommand(string? CommandLine, string? Error);

/// <summary>
/// The scope decisions of a project's assets, used to keep out-of-scope assets out of scans.
/// Matching is by name and address; host names are not resolved. The most specific asset wins, and when two
/// equally specific assets disagree, out of scope wins.
/// </summary>
public sealed partial class ScanScope
{
    private sealed record Node(Guid Id, Guid? ParentId, string Name, string Scope, string? ScopeNote);

    /// <param name="DecidedBy">The asset itself, or the ancestor it inherits its scope from.</param>
    private sealed record Rule(Guid AssetId, string Name, ScanLocation Location, Node DecidedBy)
    {
        public bool IsOut => DecidedBy.Scope == AssetScope.OutOfScope;
    }

    [GeneratedRegex(@"^(?<port>\d{1,5})(?:/\w+)?$")]
    private static partial Regex PortRegex();

    private readonly List<Rule> _rules = [];

    public static async Task<ScanScope> LoadAsync(AppDbContext dbContext, Guid projectId,
        CancellationToken cancellationToken = default)
    {
        var scope = new ScanScope();
        var assets = dbContext.Assets.AsNoTracking().Where(a => a.ProjectId == projectId);
        if (!await assets.AnyAsync(a => a.Scope == AssetScope.OutOfScope, cancellationToken)) return scope;

        var nodes = await assets.Select(a => new Node(a.Id, a.ParentId, a.Name, a.Scope, a.ScopeNote))
            .ToDictionaryAsync(n => n.Id, cancellationToken);
        foreach (var node in nodes.Values)
        {
            var path = PathFromRoot(node, nodes);
            var decidedBy = path.LastOrDefault(n => n.Scope is AssetScope.InScope or AssetScope.OutOfScope);
            if (decidedBy != null) scope._rules.Add(new Rule(node.Id, node.Name, Locate(path), decidedBy));
        }

        return scope;
    }

    private static List<Node> PathFromRoot(Node node, Dictionary<Guid, Node> nodes)
    {
        var path = new List<Node>();
        for (var cursor = node; cursor != null && !path.Contains(cursor);
             cursor = cursor.ParentId is { } parentId ? nodes.GetValueOrDefault(parentId) : null)
            path.Insert(0, cursor);
        return path;
    }

    /// <summary>Ports and paths are located on the host or web application they are nested under.</summary>
    private static ScanLocation Locate(List<Node> path)
    {
        ScanLocation? location = null;
        foreach (var name in path.Select(n => n.Name.Trim()))
        {
            var port = PortRegex().Match(name);
            if (location != null && port.Success)
                location = location with { Port = int.Parse(port.Groups["port"].Value), Path = null };
            else if (location != null && name.StartsWith('/'))
                location = location with
                {
                    Path = location.Path == null || ScanLocation.IsUnder(name, location.Path)
                        ? name
                        : location.Path.TrimEnd('/') + name
                };
            else
                location = ScanLocation.Parse(name);
        }

        return location!;
    }

    /// <summary>Why the target must not be scanned, or null when it may be.</summary>
    public string? FindBlockReason(string target) => FindBlockReason(ScanLocation.Parse(target), target);

    private string? FindBlockReason(ScanLocation target, string text)
    {
        var rule = _rules.Where(r => r.Location.Covers(target))
            .OrderBy(r => r.Location.Range?.Size ?? 0)
            .ThenByDescending(r => r.Location.Port.HasValue)
            .ThenByDescending(r => r.Location.Path?.Length ?? 0)
            .ThenByDescending(r => r.IsOut)
            .FirstOrDefault();
        return rule is { IsOut: true } ? Describe(text, rule) : null;
    }

    /// <summary>Same as <see cref="FindBlockReason(string)"/>, for a target known to be an asset.</summary>
    public string? FindBlockReason(Guid assetId)
    {
        var rule = _rules.FirstOrDefault(r => r.AssetId == assetId);
        return rule is { IsOut: true } ? Describe(rule.Name, rule) : null;
    }

    private static string Describe(string target, Rule rule)
    {
        var because = rule.DecidedBy.Name == target ? "" : $" because of the asset '{rule.DecidedBy.Name}'";
        var note = string.IsNullOrWhiteSpace(rule.DecidedBy.ScopeNote) ? "" : $" ({rule.DecidedBy.ScopeNote.Trim()})";
        return $"'{target}' is out of scope{because}{note}.";
    }

    /// <summary>
    /// Checks every target in a command line. Out-of-scope addresses inside a scanned range are added to the
    /// tool's exclusions; a tool that cannot exclude addresses must not scan that range.
    /// </summary>
    public ScopedCommand Apply(string? commandId, string? commandLine)
    {
        if (_rules.Count == 0 || string.IsNullOrWhiteSpace(commandLine)) return new ScopedCommand(commandLine, null);

        var excludeArg = commandId == null ? null : CommandDiscovery.FindById(commandId)?.ExcludeArg;
        var current = excludeArg == null
            ? null
            : Regex.Match(commandLine, $"""(?<!\S){Regex.Escape(excludeArg)}(?:\s+|=)(?<value>"[^"]*"|'[^']*'|\S+)""");
        // What the command already excludes is not a target.
        var targetsOnly = current is { Success: true } ? commandLine.Remove(current.Index, current.Length) : commandLine;

        var exclusions = new List<string>();
        foreach (var text in CommandLine.Split(targetsOnly).Skip(1).SelectMany(Candidates))
        {
            var target = ScanLocation.Parse(text);
            var reason = FindBlockReason(target, text);
            if (reason != null) return new ScopedCommand(null, reason);

            if (target.Range is { } range && range.Size > 0)
                exclusions.AddRange(_rules
                    .Where(r => r.IsOut && r.Location is { Port: null, Path: null, Range: { } excluded } && excluded.Overlaps(range))
                    .Select(r => r.Location.Host));
        }

        if (exclusions.Count == 0) return new ScopedCommand(commandLine, null);
        if (excludeArg == null)
            return new ScopedCommand(null,
                $"The range includes out-of-scope assets ({string.Join(", ", exclusions.Distinct())}) that this tool cannot skip.");

        var existing = current!.Success ? current.Groups["value"].Value.Trim('"', '\'').Split(',') : [];
        var argument = $"{excludeArg} {string.Join(",", existing.Concat(exclusions).Distinct())}";
        var scoped = current.Success
            ? commandLine.Remove(current.Index, current.Length).Insert(current.Index, argument)
            : $"{commandLine} {argument}";

        return scoped.Length > ArgumentGuard.MaxCommandLineLength
            ? new ScopedCommand(null, "The range includes too many out-of-scope assets to exclude. Scan smaller ranges.")
            : new ScopedCommand(scoped, null);
    }

    /// <summary>The parts of an argument that may be a target: <c>--url=target</c>, or a comma-separated list.</summary>
    private static IEnumerable<string> Candidates(string token)
    {
        if (token.StartsWith('-') && token.IndexOf('=') is var equals and > 0) token = token[(equals + 1)..];
        yield return token;
        if (!token.Contains(',') || IpRange.Parse(token) != null) yield break;
        foreach (var part in token.Split(',', StringSplitOptions.RemoveEmptyEntries)) yield return part;
    }
}
