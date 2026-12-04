using Reconmap.Api.Domain.Entities;

namespace Reconmap.Api.Application.Commands;

/// <summary>Maps catalog definitions to the API's response DTOs.</summary>
public static class CommandMapping
{
    public static Command ToEntity(this CommandDefinition command) => new()
    {
        Id = command.Id,
        Name = command.Name,
        Description = command.Description,
        MoreInfoUrl = command.MoreInfoUrl,
        Tags = string.Join(",", command.Tags),
        Executable = command.Executable,
        TargetTypes = command.TargetTypes,
        UsageCount = command.Usages.Count
    };

    public static CommandUsage ToEntity(this CommandUsageDefinition usage) => new()
    {
        Id = usage.Id,
        CommandId = usage.CommandId,
        Description = usage.Description,
        ExecutablePath = usage.ExecutablePath,
        DockerImage = usage.DockerImage,
        Arguments = usage.Arguments,
        OutputCapturingMode = usage.OutputCapturingMode,
        OutputFilename = usage.OutputFilename,
        OutputParser = usage.OutputParser,
        Objectives = usage.Objectives,
        Phase = usage.Phase,
        IsDefault = usage.IsDefault,
        Intrusive = usage.Intrusive,
        RequiredArgs = usage.RequiredArgs
    };
}
