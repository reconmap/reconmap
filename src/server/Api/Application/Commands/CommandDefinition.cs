namespace Reconmap.Api.Application.Commands;

/// <summary>
/// A security tool from the command catalog (<c>commands/*.yaml</c>).
/// </summary>
public class CommandDefinition
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? MoreInfoUrl { get; set; }
    public string[] Tags { get; set; } = [];

    /// <summary>The program the runner executes. Never changed by the LLM.</summary>
    public string Executable { get; set; } = string.Empty;

    /// <summary>Informational: an image that ships the tool. The runner does not use it.</summary>
    public string? DockerImage { get; set; }

    /// <summary>Target types (url, domain, hostname, ip, code_repo) the tool can be pointed at.</summary>
    public string[] TargetTypes { get; set; } = [];

    /// <summary>Arguments that adapted command lines must never contain (exact token or <c>--flag=</c> prefix).</summary>
    public string[] DeniedArgs { get; set; } = [];

    /// <summary>The flag that takes a comma-separated list of addresses to skip when scanning a range, if the tool has one.</summary>
    public string? ExcludeArg { get; set; }

    public List<CommandUsageDefinition> Usages { get; set; } = [];

    /// <summary>The file this definition was loaded from, for error messages.</summary>
    public string? SourceFile { get; set; }
}

/// <summary>
/// One example invocation of a tool. The LLM picks examples and may adapt their arguments.
/// </summary>
public class CommandUsageDefinition
{
    public string Id { get; set; } = string.Empty;
    public string CommandId { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ExecutablePath { get; set; }
    public string? DockerImage { get; set; }
    public string? Arguments { get; set; }
    public string OutputCapturingMode { get; set; } = "none";
    public string? OutputFilename { get; set; }
    public string? OutputParser { get; set; }

    /// <summary>Scan objectives (see <c>ScanObjectives</c>) this example serves.</summary>
    public string[] Objectives { get; set; } = [];

    /// <summary>Execution phase, used to order the tasks of a scan.</summary>
    public string Phase { get; set; } = CommandPhases.Discovery;

    /// <summary>Used by the rule-based recommendation (when no AI provider is available).</summary>
    public bool IsDefault { get; set; }

    /// <summary>Active/intrusive examples (brute force, exploitation) are never scheduled automatically.</summary>
    public bool Intrusive { get; set; }

    /// <summary>Tokens adapted arguments must keep, so the output can still be captured and parsed.</summary>
    public string[] RequiredArgs { get; set; } = [];
}

public static class CommandPhases
{
    public const string Recon = "recon";
    public const string Discovery = "discovery";
    public const string Enumeration = "enumeration";
    public const string Vulnerability = "vulnerability";
    public const string Analysis = "analysis";

    public static readonly string[] Ordered = [Recon, Discovery, Enumeration, Vulnerability, Analysis];

    public static int Rank(string phase)
    {
        var index = Array.FindIndex(Ordered, p => p.Equals(phase, StringComparison.OrdinalIgnoreCase));
        return index < 0 ? Ordered.Length : index;
    }
}

public static class CommandTargetTypes
{
    public static readonly string[] All = ["url", "domain", "hostname", "ip", "code_repo"];
}

public static class OutputCapturingModes
{
    public static readonly string[] All = ["none", "stdout", "file"];
}
