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
/// and queues one "once" command schedule per task for the runner to pick up.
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

        // The runner picks up "once" schedules; each one points back at its task so it can report progress.
        foreach (var task in run.Tasks)
        {
            dbContext.CommandSchedules.Add(new CommandSchedule
            {
                CreatedById = spec.CreatedById,
                CommandId = task.CommandId,
                CommandUsageId = task.CommandUsageId,
                ProjectId = run.ProjectId,
                ArgumentValues = $"{task.ExecutablePath} {task.Arguments}".Trim(),
                CronExpression = "once",
                ScanRunTaskId = task.Id,
                RepositoryId = spec.RepositoryId
            });
        }

        await dbContext.SaveChangesAsync();

        return new ScanRunScheduleResult(run, null);
    }
}
