namespace Reconmap.Api.Application.Commands;

/// <summary>
/// Validates arguments an LLM adapted from a catalog example before they can be scheduled on a runner.
/// The runner executes commands without a shell, so these rules are defence in depth: they keep the
/// command pointed at the requested target, keep its output parseable and keep it away from dangerous flags.
/// </summary>
public static class ArgumentGuard
{
    /// <summary>Same limit as <c>command_schedule.argument_values</c>.</summary>
    public const int MaxCommandLineLength = 1000;

    private static readonly string[] ShellMetacharacters = [";", "|", "&", "$", "`", "<", ">"];

    public sealed record Result(bool Accepted, string? Reason)
    {
        public static readonly Result Ok = new(true, null);
        public static Result Reject(string reason) => new(false, reason);
    }

    /// <param name="arguments">The adapted arguments, with placeholders already resolved.</param>
    public static Result Check(CommandDefinition command, CommandUsageDefinition usage, string? arguments,
        string target, string targetType)
    {
        if (string.IsNullOrWhiteSpace(arguments)) return Result.Reject("arguments are empty");

        if (command.Executable.Length + 1 + arguments.Length > MaxCommandLineLength)
            return Result.Reject($"command line is longer than {MaxCommandLineLength} characters");

        if (CommandArguments.HasPlaceholders(arguments)) return Result.Reject("arguments contain unresolved placeholders");

        if (arguments.Any(char.IsControl)) return Result.Reject("arguments contain control characters");

        // The target itself may legitimately contain characters such as '&' (URL query strings).
        var withoutTarget = arguments.Replace(target, string.Empty, StringComparison.OrdinalIgnoreCase);
        var metacharacter = ShellMetacharacters.FirstOrDefault(withoutTarget.Contains);
        if (metacharacter != null) return Result.Reject($"arguments contain shell metacharacter '{metacharacter}'");

        var tokens = CommandLine.Split(arguments);

        if (tokens.Count > 0 && tokens[0].Equals(command.Executable, StringComparison.OrdinalIgnoreCase))
            return Result.Reject("arguments must not repeat the executable");

        var missing = usage.RequiredArgs.FirstOrDefault(r => !tokens.Contains(r));
        if (missing != null) return Result.Reject($"required argument '{missing}' was removed");

        // Only when the example names the file literally (some tools derive it, e.g. "-oJ out" writes out.json).
        if (usage.OutputCapturingMode == "file" && !string.IsNullOrEmpty(usage.OutputFilename) &&
            usage.Arguments?.Contains(usage.OutputFilename, StringComparison.Ordinal) == true &&
            !tokens.Any(t => t.Contains(usage.OutputFilename, StringComparison.Ordinal)))
            return Result.Reject($"output file '{usage.OutputFilename}' was removed");

        var denied = tokens.FirstOrDefault(t => IsDenied(t, command.DeniedArgs));
        if (denied != null) return Result.Reject($"argument '{denied}' is not allowed for {command.Id}");

        if (targetType == "code_repo")
        {
            // Code scanners run inside a fresh clone: keep them there.
            var outside = tokens.FirstOrDefault(PointsOutsideWorkingDirectory);
            if (outside != null) return Result.Reject($"argument '{outside}' points outside the repository");
        }
        else
        {
            var host = CommandArguments.ExtractHost(target, targetType);
            if (!tokens.Any(t => t.Contains(host, StringComparison.OrdinalIgnoreCase)))
                return Result.Reject("arguments no longer contain the target");
        }

        return Result.Ok;
    }

    // "--output=/etc/x", "dir:/", "../other" and "~/x" all leave the clone.
    private static bool PointsOutsideWorkingDirectory(string token) =>
        token.Split('=', ':', ',').Any(part =>
            part.StartsWith('/') || part.StartsWith('~') || part.Split('/', '\\').Contains(".."));

    /// <summary>True when the token is a denied flag, either alone or as <c>--flag=value</c>.</summary>
    public static bool IsDenied(string token, IEnumerable<string> deniedArgs) =>
        deniedArgs.Any(d => token.Equals(d, StringComparison.Ordinal) ||
                            (d.StartsWith('-') && token.StartsWith(d + "=", StringComparison.Ordinal)));
}
