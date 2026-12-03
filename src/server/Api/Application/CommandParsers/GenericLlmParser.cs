using Reconmap.Api.Application.Commands;
using Reconmap.Api.Application.Services;
using Reconmap.Api.Common;
using Reconmap.Api.Controllers;
using Reconmap.Api.Domain.Entities;

namespace Reconmap.Api.Application.CommandParsers;

public class GenericLlmParser(IAiService aiService, IAttachmentStorage attachmentStorage) : ICommandParser
{
    public string Name => "Generic LLM";
    public string Description => "Parses any tool output using an LLM";
    public string ExternalUrl => string.Empty;
    public bool IsConfigured => true;

    public CommandParserResult Parse(CommandProcessorJob job)
    {
        var result = new CommandParserResult();

        var commandUsage = CommandDiscovery.FindUsageById(job.CommandUsageId);
        var command = commandUsage == null ? null : CommandDiscovery.FindById(commandUsage.CommandId);
        // e.g. "Nikto: Only check interesting files, misconfigurations and information disclosure (faster)."
        var toolName = command == null
            ? commandUsage?.Description ?? "Unknown Tool"
            : $"{command.Name}: {commandUsage!.Description}";

        using var stream = attachmentStorage.GetFileStreamAsync(job.FilePath).GetAwaiter().GetResult();
        using var reader = new StreamReader(stream);
        var output = reader.ReadToEnd();

        if (output.Length > 10000)
        {
            output = output[..10000] + "... [truncated]";
        }

        var aiResult = aiService.ParseCommandOutputAsync(toolName, output, job.ProjectId, job.UserId).GetAwaiter().GetResult();

        foreach (var aiAsset in aiResult.Assets)
        {
            result.AddAsset(ToAsset(aiAsset));
        }

        foreach (var aiFinding in aiResult.Findings)
        {
            result.AddFinding(new Finding
            {
                Summary = aiFinding.Summary,
                Description = aiFinding.Description,
                Risk = aiFinding.Risk,
                Remediation = aiFinding.Remediation,
                ProofOfConcept = aiFinding.ProofOfConcept
            });
        }

        return result;
    }

    private static Asset ToAsset(AiAsset aiAsset)
    {
        var asset = new Asset { Name = aiAsset.Name, Type = aiAsset.Type };
        foreach (var child in aiAsset.Children)
            asset.AddChild(ToAsset(child));
        return asset;
    }
}
