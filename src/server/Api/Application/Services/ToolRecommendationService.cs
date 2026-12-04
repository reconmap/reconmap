using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Reconmap.Api.Application.Commands;
using Reconmap.Api.Domain.Entities;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Reconmap.Api.Common;

namespace Reconmap.Api.Application.Services;

public interface IToolRecommendationService
{
    Task<ToolRecommendationResponse> RecommendToolsAsync(ToolRecommendationRequest request);
}

public class ToolRecommendationService(IAiChatClientFactory clientFactory, ILogger<ToolRecommendationService> logger) : IToolRecommendationService
{
    /// <summary>Upper bound on the tasks one scan schedules, whatever the model asks for.</summary>
    internal const int MaxRecommendations = 12;

    public async Task<ToolRecommendationResponse> RecommendToolsAsync(ToolRecommendationRequest request)
    {
        request.TargetType = request.TargetType.ToLowerInvariant();

        try
        {
            var response = await GetAiRecommendationsAsync(request);
            if (response != null && response.Recommendations.Any())
            {
                return response;
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "AI tool recommendation failed or is not configured. Falling back to rule-based.");
        }

        return GetRuleBasedRecommendations(request);
    }

    /// <summary>
    /// Catalog examples that fit the target type and objective, in execution order (phase, then tool).
    /// Intrusive examples are never scheduled automatically.
    /// </summary>
    internal static List<(CommandDefinition Command, CommandUsageDefinition Usage)> ApplicableUsages(ToolRecommendationRequest request)
    {
        var fullRecon = string.IsNullOrEmpty(request.Objective) ||
                        request.Objective.Equals(ScanObjectives.FullReconnaissance, StringComparison.OrdinalIgnoreCase);

        return CommandDiscovery.GetAll()
            .Where(c => c.TargetTypes.Contains(request.TargetType))
            .SelectMany(c => c.Usages.Select(u => (Command: c, Usage: u)))
            .Where(a => !a.Usage.Intrusive)
            .Where(a => fullRecon
                ? a.Usage.Objectives.Length > 0
                : a.Usage.Objectives.Contains(request.Objective, StringComparer.OrdinalIgnoreCase))
            .OrderBy(a => CommandPhases.Rank(a.Usage.Phase))
            .ThenBy(a => a.Command.Id, StringComparer.Ordinal)
            .ToList();
    }

    private async Task<ToolRecommendationResponse?> GetAiRecommendationsAsync(ToolRecommendationRequest request)
    {
        var applicable = ApplicableUsages(request);
        if (applicable.Count == 0) return null;

        var context = await clientFactory.CreateAsync(
            new AiUsageContext(AiFeatures.ToolRecommendation, request.ProjectId == Guid.Empty ? null : request.ProjectId));

        var catalog = applicable.Select(a => new
        {
            commandId = a.Command.Id,
            usageId = a.Usage.Id,
            tool = a.Command.Name,
            description = a.Usage.Description,
            phase = a.Usage.Phase,
            arguments = a.Usage.Arguments,
            mustKeep = a.Usage.RequiredArgs.Length > 0 ? a.Usage.RequiredArgs : null
        });

        var prompt = $$"""
            You are a penetration tester planning an automated scan.
            Target: '{{request.Target}}' (type: {{request.TargetType}}). Objective: '{{request.Objective}}'.

            The catalog below lists example invocations of the security tools available on the runner.
            Choose the examples that best serve the objective for this target, at most {{MaxRecommendations}}, in the order they should run.
            Prefer a small, complementary set over running every similar example.

            You may adapt an example's arguments to this target and objective (for example ports, rate limits,
            templates, wordlists, depth or scope). When you do, follow these rules:
            - Use only commandId/usageId pairs from the catalog. Never invent tools.
            - Return only the arguments, never the executable.
            - Keep the placeholders written in triple braces, such as Host or URL (they are replaced with the target), or write the target literally.
            - Keep every "mustKeep" token and the output file names, so the results can be parsed.
            - Do not use shell syntax (pipes, redirection, ;, &, $, backticks). Commands run without a shell.
            - Stay non-destructive: no brute forcing, exploitation or denial-of-service options.
            Omit "arguments" to run the example unchanged.

            Return strictly this JSON:
            {
              "strategy": "one or two sentences describing the plan",
              "recommendations": [
                { "commandId": "string", "usageId": "string", "arguments": "string (optional)", "rationale": "why this tool for this target" }
              ]
            }

            Catalog: {{JsonSerializer.Serialize(catalog, CatalogJsonOptions)}}
            """;

        var response = await context.Client.GetResponseAsync(
            prompt,
            new ChatOptions
            {
                Instructions = "You return strictly valid JSON.",
                MaxOutputTokens = context.MaxOutputTokens
            });

        var json = response.Text;
        if (json.Contains("```json"))
            json = json.Split("```json")[1].Split("```")[0];
        else if (json.Contains("```"))
            json = json.Split("```")[1].Split("```")[0];

        AiPlan? plan;
        try
        {
            plan = JsonSerializer.Deserialize<AiPlan>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (JsonException)
        {
            return null;
        }

        if (plan?.Recommendations == null) return null;

        var result = new ToolRecommendationResponse { Strategy = plan.Strategy ?? string.Empty };
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in plan.Recommendations)
        {
            // Only accept catalog entries that apply to this target; drop anything the model made up.
            var match = applicable.FirstOrDefault(a =>
                a.Command.Id.Equals(item.CommandId, StringComparison.OrdinalIgnoreCase) &&
                a.Usage.Id.Equals(item.UsageId, StringComparison.OrdinalIgnoreCase));
            if (match.Command == null || !seen.Add(match.Usage.Id)) continue;

            var recommendation = BuildRecommendation(match.Command, match.Usage, request, item.Rationale, item.Arguments);
            if (recommendation == null) continue;

            recommendation.Order = result.Recommendations.Count + 1;
            result.Recommendations.Add(recommendation);
            if (result.Recommendations.Count >= MaxRecommendations) break;
        }

        return result;
    }

    private ToolRecommendationResponse GetRuleBasedRecommendations(ToolRecommendationRequest request)
    {
        var response = new ToolRecommendationResponse();

        // Without AI only the baseline example of each tool runs; the rest of the catalog needs the model to choose.
        foreach (var (cmd, usage) in ApplicableUsages(request).Where(a => a.Usage.IsDefault).Take(MaxRecommendations))
        {
            var recommendation = BuildRecommendation(cmd, usage, request,
                $"{request.Objective} for {request.TargetType} targets.");
            if (recommendation == null) continue;

            recommendation.Order = response.Recommendations.Count + 1;
            response.Recommendations.Add(recommendation);
        }

        response.Strategy = response.Recommendations.Count == 0
            ? $"No tool supports the '{request.Objective}' objective for {request.TargetType} targets."
            : $"{request.Objective}: run {string.Join(", ", response.Recommendations.Select(r => r.CommandName))} against {request.Target}.";

        return response;
    }

    private ToolRecommendation? BuildRecommendation(CommandDefinition cmd, CommandUsageDefinition usage,
        ToolRecommendationRequest request, string? rationale, string? adaptedArguments = null)
    {
        var arguments = CommandArguments.Resolve(usage.Arguments, request.Target, request.TargetType);
        if (arguments == null)
        {
            logger.LogWarning("Skipping {Usage}: arguments contain placeholders that cannot be resolved for target type {TargetType}",
                usage.Id, request.TargetType);
            return null;
        }

        var adapted = false;
        if (!string.IsNullOrWhiteSpace(adaptedArguments))
        {
            var candidate = CommandArguments.Resolve(adaptedArguments.Trim(), request.Target, request.TargetType);
            var check = candidate == null
                ? ArgumentGuard.Result.Reject("arguments contain placeholders that cannot be resolved")
                : ArgumentGuard.Check(cmd, usage, candidate, request.Target, request.TargetType);

            if (check.Accepted && candidate != arguments)
            {
                arguments = candidate!;
                adapted = true;
            }
            else if (!check.Accepted)
            {
                logger.LogWarning("Ignoring AI-adapted arguments for {Usage} ({Reason}); using the catalog example instead",
                    usage.Id, check.Reason);
            }
        }

        return new ToolRecommendation
        {
            CommandId = cmd.Id,
            CommandName = cmd.Name,
            Description = usage.Description ?? cmd.Description,
            UsageId = usage.Id,
            ExecutablePath = usage.ExecutablePath,
            Arguments = arguments,
            ArgumentsAdapted = adapted,
            Rationale = string.IsNullOrWhiteSpace(rationale) ? usage.Description ?? cmd.Description : rationale
        };
    }

    private static readonly JsonSerializerOptions CatalogJsonOptions = new()
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    private sealed class AiPlan
    {
        public string? Strategy { get; set; }
        public List<AiItem>? Recommendations { get; set; }
    }

    private sealed class AiItem
    {
        public string? CommandId { get; set; }
        public string? UsageId { get; set; }
        public string? Arguments { get; set; }
        public string? Rationale { get; set; }
    }
}
