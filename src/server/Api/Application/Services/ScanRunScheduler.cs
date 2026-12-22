using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;

namespace Reconmap.Api.Application.Services;

public sealed class ScanRunSpec
{
    public Guid ProjectId { get; init; }
    public int CreatedById { get; init; }
    public required string Target { get; init; }
    public required string TargetType { get; init; }
    public required string Objective { get; init; }
    public Guid? RepositoryId { get; init; }
}

public sealed record ScanRunScheduleResult(ScanRun? Run, string? Error);

/// <summary>
/// Turns a target into a scan run: asks for tool recommendations, stores the run and its tasks,
/// and queues one job per task for a runner to pick up.
/// </summary>
public static class ScanRunScheduler
{
    public static async Task<ScanRunScheduleResult> ScheduleAsync(AppDbContext dbContext,
        IToolRecommendationService recommendationService, ScanRunSpec spec)
    {
        var recommendations = await recommendationService.RecommendToolsAsync(new ToolRecommendationRequest
        {
            Target = spec.Target,
            TargetType = spec.TargetType,
            Objective = spec.Objective,
            ProjectId = spec.ProjectId
        });

        if (recommendations.Recommendations.Count == 0)
            return new ScanRunScheduleResult(null, recommendations.Strategy);

        var run = new ScanRun
        {
            ProjectId = spec.ProjectId,
            CreatedById = spec.CreatedById,
            Target = spec.Target,
            TargetType = spec.TargetType.ToLowerInvariant(),
            Objective = spec.Objective,
            Strategy = recommendations.Strategy,
            RepositoryId = spec.RepositoryId
        };

        foreach (var rec in recommendations.Recommendations)
        {
            run.Tasks.Add(new ScanRunTask
            {
                Position = rec.Order,
                CommandId = rec.CommandId,
                CommandName = rec.CommandName,
                CommandUsageId = rec.UsageId,
                ExecutablePath = rec.ExecutablePath,
                Arguments = rec.Arguments,
                ArgumentsAdapted = rec.ArgumentsAdapted,
                Rationale = rec.Rationale
            });
        }

        dbContext.ScanRuns.Add(run);
        await dbContext.SaveChangesAsync();

        // Each job points back at its task, whose status follows the job's.
        foreach (var task in run.Tasks)
        {
            dbContext.Jobs.Add(new Job
            {
                CommandId = task.CommandId,
                CommandUsageId = task.CommandUsageId,
                ProjectId = run.ProjectId,
                CommandLine = $"{task.ExecutablePath} {task.Arguments}".Trim(),
                ScanRunTaskId = task.Id,
                RepositoryId = spec.RepositoryId
            });
        }

        await dbContext.SaveChangesAsync();

        return new ScanRunScheduleResult(run, null);
    }
}
