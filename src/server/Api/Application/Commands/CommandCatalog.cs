using YamlDotNet.Core;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Reconmap.Api.Application.Commands;

/// <summary>
/// Loads and validates the command catalog: one YAML file per tool, each with many usage examples.
/// </summary>
public static class CommandCatalog
{
    public const string DefaultDirectoryName = "commands";

    private static readonly IDeserializer Deserializer = new DeserializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .Build();

    /// <summary>The catalog that ships with the API, next to the binaries.</summary>
    public static string DefaultDirectory => Path.Combine(AppContext.BaseDirectory, DefaultDirectoryName);

    /// <summary>
    /// Loads every <c>*.yaml</c>/<c>*.yml</c> file in the given directories (missing directories are skipped).
    /// Throws <see cref="CommandCatalogException"/> listing every problem found.
    /// </summary>
    /// <param name="parserExists">Checks that an output parser name resolves; null skips the check.</param>
    public static IReadOnlyList<CommandDefinition> Load(IEnumerable<string> directories, Func<string, bool>? parserExists = null)
    {
        var errors = new List<string>();
        var commands = new List<CommandDefinition>();

        foreach (var directory in directories.Where(d => !string.IsNullOrWhiteSpace(d)).Distinct())
        {
            if (!Directory.Exists(directory)) continue;

            var files = Directory.EnumerateFiles(directory, "*.yaml")
                .Concat(Directory.EnumerateFiles(directory, "*.yml"))
                .OrderBy(f => f, StringComparer.Ordinal);
            foreach (var file in files)
            {
                try
                {
                    var command = Parse(File.ReadAllText(file), file);
                    if (command != null) commands.Add(command);
                }
                catch (YamlException ex)
                {
                    errors.Add($"{file}: invalid YAML at line {ex.Start.Line}: {ex.InnerException?.Message ?? ex.Message}");
                }
            }
        }

        errors.AddRange(Validate(commands, parserExists));
        if (errors.Count > 0) throw new CommandCatalogException(errors);

        return commands;
    }

    public static CommandDefinition? Parse(string yaml, string? sourceFile = null)
    {
        var file = Deserializer.Deserialize<CommandFile?>(yaml);
        if (file == null) return null;

        var command = new CommandDefinition
        {
            Id = file.Id?.Trim() ?? string.Empty,
            Name = file.Name?.Trim() ?? string.Empty,
            Description = file.Description?.Trim() ?? string.Empty,
            MoreInfoUrl = file.MoreInfoUrl,
            Tags = file.Tags?.ToArray() ?? [],
            Executable = file.Executable?.Trim() ?? string.Empty,
            DockerImage = file.DockerImage,
            TargetTypes = file.TargetTypes?.Select(t => t.ToLowerInvariant()).ToArray() ?? [],
            DeniedArgs = file.DeniedArgs?.ToArray() ?? [],
            ExcludeArg = string.IsNullOrWhiteSpace(file.ExcludeArg) ? null : file.ExcludeArg.Trim(),
            SourceFile = sourceFile
        };

        foreach (var usage in file.Usages ?? [])
        {
            command.Usages.Add(new CommandUsageDefinition
            {
                Id = usage.Id?.Trim() ?? string.Empty,
                CommandId = command.Id,
                Description = usage.Description?.Trim(),
                ExecutablePath = command.Executable,
                DockerImage = command.DockerImage,
                Arguments = usage.Arguments?.Trim() ?? string.Empty,
                OutputCapturingMode = usage.Output?.Capture?.ToLowerInvariant() ?? "none",
                OutputFilename = usage.Output?.File,
                OutputParser = usage.Output?.Parser,
                Objectives = usage.Objectives?.ToArray() ?? [],
                Phase = usage.Phase?.ToLowerInvariant() ?? CommandPhases.Discovery,
                IsDefault = usage.Default,
                Intrusive = usage.Intrusive,
                RequiredArgs = usage.RequiredArgs?.ToArray() ?? []
            });
        }

        return command;
    }

    internal static IEnumerable<string> Validate(IReadOnlyList<CommandDefinition> commands, Func<string, bool>? parserExists)
    {
        var commandIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var usageIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var command in commands)
        {
            var where = command.SourceFile ?? command.Id;

            if (string.IsNullOrEmpty(command.Id)) yield return $"{where}: command has no id";
            else if (!commandIds.Add(command.Id)) yield return $"{where}: duplicate command id '{command.Id}'";

            if (string.IsNullOrEmpty(command.Name)) yield return $"{where}: command '{command.Id}' has no name";
            if (string.IsNullOrEmpty(command.Executable)) yield return $"{where}: command '{command.Id}' has no executable";
            if (command.Usages.Count == 0) yield return $"{where}: command '{command.Id}' has no usages";

            foreach (var type in command.TargetTypes.Where(t => !CommandTargetTypes.All.Contains(t)))
                yield return $"{where}: unknown target type '{type}'";

            if (command.ExcludeArg != null && !command.ExcludeArg.StartsWith('-'))
                yield return $"{where}: excludeArg '{command.ExcludeArg}' is not a flag";

            foreach (var usage in command.Usages)
            {
                var u = $"{where}: usage '{usage.Id}'";

                if (string.IsNullOrEmpty(usage.Id)) yield return $"{where}: a usage has no id";
                else if (!usageIds.Add(usage.Id)) yield return $"{where}: duplicate usage id '{usage.Id}'";

                if (!OutputCapturingModes.All.Contains(usage.OutputCapturingMode))
                    yield return $"{u} has unknown output capture '{usage.OutputCapturingMode}'";
                if (usage.OutputCapturingMode == "file" && string.IsNullOrWhiteSpace(usage.OutputFilename))
                    yield return $"{u} captures a file but names none";
                if (usage.OutputCapturingMode != "none" && string.IsNullOrWhiteSpace(usage.OutputParser))
                    yield return $"{u} captures output but names no parser";
                if (!string.IsNullOrWhiteSpace(usage.OutputParser) && parserExists != null && !parserExists(usage.OutputParser))
                    yield return $"{u} uses unknown parser '{usage.OutputParser}'";
                if (CommandPhases.Rank(usage.Phase) == CommandPhases.Ordered.Length)
                    yield return $"{u} has unknown phase '{usage.Phase}'";

                var tokens = CommandLine.Split(usage.Arguments);
                foreach (var required in usage.RequiredArgs.Where(r => !tokens.Contains(r)))
                    yield return $"{u} requires '{required}' but its arguments do not contain it";
                foreach (var denied in tokens.Where(t => ArgumentGuard.IsDenied(t, command.DeniedArgs)))
                    yield return $"{u} uses denied argument '{denied}'";
            }
        }
    }

    // YAML shape. Kept separate from the domain types so the file format can evolve independently.
    private sealed class CommandFile
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
        public string? MoreInfoUrl { get; set; }
        public List<string>? Tags { get; set; }
        public string? Executable { get; set; }
        public string? DockerImage { get; set; }
        public List<string>? TargetTypes { get; set; }
        public List<string>? DeniedArgs { get; set; }
        public string? ExcludeArg { get; set; }
        public List<UsageFile>? Usages { get; set; }
    }

    private sealed class UsageFile
    {
        public string? Id { get; set; }
        public string? Description { get; set; }
        public List<string>? Objectives { get; set; }
        public string? Phase { get; set; }
        public bool Default { get; set; }
        public bool Intrusive { get; set; }
        public string? Arguments { get; set; }
        public List<string>? RequiredArgs { get; set; }
        public OutputFile? Output { get; set; }
    }

    private sealed class OutputFile
    {
        public string? Capture { get; set; }
        public string? File { get; set; }
        public string? Parser { get; set; }
    }
}

public class CommandCatalogException(IReadOnlyList<string> errors)
    : Exception("Invalid command catalog:\n  " + string.Join("\n  ", errors))
{
    public IReadOnlyList<string> Errors { get; } = errors;
}
