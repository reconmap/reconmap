using Reconmap.Api.Application.Services;

namespace Reconmap.Api.Application.Commands;

/// <summary>
/// Read access to the command catalog. The catalog ships as <c>commands/*.yaml</c> next to the API binaries;
/// operators can add directories with <c>Commands:ExtraCatalogPaths</c> (see <see cref="Initialize"/>).
/// </summary>
public static class CommandDiscovery
{
    private static Lazy<IReadOnlyList<CommandDefinition>> _commands = CreateLoader([CommandCatalog.DefaultDirectory]);

    /// <summary>
    /// Loads the catalog from the shipped directory plus <paramref name="extraDirectories"/>, failing fast on any
    /// invalid definition.
    /// </summary>
    public static IReadOnlyList<CommandDefinition> Initialize(IEnumerable<string>? extraDirectories = null)
    {
        var directories = new[] { CommandCatalog.DefaultDirectory }.Concat(extraDirectories ?? []).ToList();
        _commands = CreateLoader(directories);
        return _commands.Value;
    }

    private static Lazy<IReadOnlyList<CommandDefinition>> CreateLoader(IReadOnlyList<string> directories) =>
        new(() => CommandCatalog.Load(directories, CommandParserDiscovery.Exists), true);

    public static IReadOnlyList<CommandDefinition> GetAll() => _commands.Value;

    public static CommandDefinition? FindById(string id) =>
        _commands.Value.FirstOrDefault(c => c.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    public static CommandUsageDefinition? FindUsageById(string usageId) =>
        _commands.Value.SelectMany(c => c.Usages)
            .FirstOrDefault(u => u.Id.Equals(usageId, StringComparison.OrdinalIgnoreCase));
}
