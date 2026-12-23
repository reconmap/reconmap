using Cronos;
using Microsoft.EntityFrameworkCore;
using Reconmap.Api.Application.Commands;
using Reconmap.Api.Common.Messaging;
using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;

namespace Reconmap.Api.Application.Services;

/// <summary>A job as shown to users.</summary>
public sealed record JobView
{
    public int Id { get; init; }
    public required string Status { get; init; }
    public string? CommandId { get; init; }
    public string? CommandName { get; init; }
    public string? CommandLine { get; init; }
    public Guid? ProjectId { get; init; }
    public string? ProjectName { get; init; }
    public int? RunnerId { get; init; }
    public string? RunnerName { get; init; }
    public int? ScanRunId { get; init; }
    public string? Error { get; init; }
    public DateTime? CreatedAt { get; init; }
    public DateTime? StartedAt { get; init; }
    public DateTime? FinishedAt { get; init; }

    /// <summary>True for failed jobs that have not been retried yet.</summary>
    public bool CanRetry { get; init; }
}

/// <summary>Queues jobs and hands them out to runners. See <see cref="Job"/>.</summary>
public sealed class JobService(AppDbContext dbContext, IMessageQueue messageQueue)
{
    /// <summary>How long a runner may go without renewing before its job is considered lost.</summary>
    public static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(5);

    public const string LostRunnerError = "The runner stopped responding while running this job.";
    public const string CancelledError = "Cancelled before it started.";

    private const int MaxConflictRetries = 5;

    /// <summary>Lists unfinished jobs first, then the most recent ones.</summary>
    /// <param name="projectIds">Only return jobs of these projects; null for no restriction.</param>
    public async Task<List<JobView>> ListAsync(int? runnerId, string? status, IReadOnlyList<Guid>? projectIds, int limit,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Jobs.AsNoTracking();
        if (runnerId.HasValue) query = query.Where(j => j.RunnerId == runnerId);
        if (!string.IsNullOrEmpty(status)) query = query.Where(j => j.Status == status);
        if (projectIds != null) query = query.Where(j => j.ProjectId != null && projectIds.Contains(j.ProjectId.Value));

        var jobs = await query
            .OrderBy(j => j.Status == JobStatus.Running ? 0 : j.Status == JobStatus.Queued ? 1 : 2)
            .ThenByDescending(j => j.Id)
            .Take(Math.Clamp(limit, 1, 100))
            .Select(j => new JobView
            {
                Id = j.Id,
                Status = j.Status,
                CommandId = j.CommandId,
                CommandLine = j.CommandLine,
                ProjectId = j.ProjectId,
                ProjectName = dbContext.Projects.Where(p => p.Id == j.ProjectId).Select(p => p.Name).FirstOrDefault(),
                RunnerId = j.RunnerId,
                RunnerName = dbContext.Runners.Where(r => r.Id == j.RunnerId).Select(r => r.Name).FirstOrDefault(),
                ScanRunId = dbContext.ScanRunTasks.Where(t => t.Id == j.ScanRunTaskId).Select(t => (int?)t.ScanRunId).FirstOrDefault(),
                Error = j.Error,
                CreatedAt = j.CreatedAt,
                StartedAt = j.StartedAt,
                FinishedAt = j.FinishedAt,
                CanRetry = j.Status == JobStatus.Failed && !dbContext.Jobs.Any(r => r.RetryOfId == j.Id)
            })
            .ToListAsync(cancellationToken);

        return jobs.ConvertAll(j => j with
        {
            CommandName = j.CommandId == null ? null : CommandDiscovery.FindById(j.CommandId)?.Name
        });
    }

    /// <summary>
    /// Leases the oldest queued job to the runner, or returns null when there is none. Jobs that would reach an
    /// out-of-scope asset fail instead: this is the last check before a command runs, whatever queued it.
    /// </summary>
    public async Task<Job?> ClaimAsync(int runnerId, CancellationToken cancellationToken = default)
    {
        var conflicts = 0;
        while (conflicts < MaxConflictRetries)
        {
            var job = await dbContext.Jobs.Where(j => j.Status == JobStatus.Queued)
                .OrderBy(j => j.Id).FirstOrDefaultAsync(cancellationToken);
            if (job == null) return null;

            var outOfScope = await ApplyScopeAsync(job, cancellationToken);
            if (outOfScope != null)
            {
                if (!await CloseAsync(job, JobStatus.Failed, outOfScope, null, cancellationToken)) conflicts++;
                continue;
            }

            job.Status = JobStatus.Running;
            job.RunnerId = runnerId;
            job.StartedAt = DateTime.UtcNow;
            job.LeaseExpiresAt = DateTime.UtcNow + LeaseDuration;
            await ScanRunPipeline.ApplyTaskStatusAsync(dbContext, job.ScanRunTaskId, ScanStatus.Running,
                cancellationToken: cancellationToken);

            if (await TrySaveAsync(cancellationToken)) return job;
            conflicts++;
        }

        return null; // Other runners keep winning; this one asks again on its next poll.
    }

    /// <summary>
    /// Applies the project's current scope to the job's command line, without saving.
    /// Returns the reason when the job must not run.
    /// </summary>
    private async Task<string?> ApplyScopeAsync(Job job, CancellationToken cancellationToken)
    {
        if (job.ProjectId == null) return null;
        var scope = await ScanScope.LoadAsync(dbContext, job.ProjectId.Value, cancellationToken);

        if (job.RepositoryId.HasValue)
        {
            var assetId = await dbContext.ProjectRepositories.Where(r => r.Id == job.RepositoryId)
                .Select(r => r.AssetId).FirstOrDefaultAsync(cancellationToken);
            var reason = scope.FindBlockReason(assetId);
            if (reason != null) return reason;
        }

        var scoped = scope.Apply(job.CommandId, job.CommandLine);
        if (scoped.Error != null) return scoped.Error;
        if (scoped.CommandLine == job.CommandLine) return null;

        job.CommandLine = scoped.CommandLine;
        var task = await dbContext.ScanRunTasks.FirstOrDefaultAsync(t => t.Id == job.ScanRunTaskId, cancellationToken);
        if (task != null) // The scan page shows the exact command that runs.
            task.Arguments = scoped.CommandLine![(task.ExecutablePath?.Length ?? 0)..].Trim();
        return null;
    }

    /// <summary>Extends the runner's lease. False means the job is no longer the runner's and it must stop.</summary>
    public async Task<bool> RenewAsync(int jobId, int runnerId, CancellationToken cancellationToken = default)
    {
        var job = await FindHeldAsync(jobId, runnerId, cancellationToken);
        if (job == null) return false;

        job.LeaseExpiresAt = DateTime.UtcNow + LeaseDuration;
        return await TrySaveAsync(cancellationToken);
    }

    /// <summary>Records the result of a job. False means the job is no longer the runner's.</summary>
    public async Task<bool> FinishAsync(int jobId, int runnerId, bool succeeded, string? error, string? commitSha,
        CancellationToken cancellationToken = default)
    {
        // A lease renewal may be saved between our read and our write; the result must not be lost to it.
        for (var attempt = 0; attempt < MaxConflictRetries; attempt++)
        {
            var job = await FindHeldAsync(jobId, runnerId, cancellationToken);
            if (job == null) return false;
            if (await CloseAsync(job, succeeded ? JobStatus.Succeeded : JobStatus.Failed, error, commitSha, cancellationToken))
                return true;
        }

        return false;
    }

    /// <summary>Queues a failed job again, as a new job. Returns the reason when it cannot be retried.</summary>
    public async Task<string?> RetryAsync(Job job, CancellationToken cancellationToken = default)
    {
        if (job.Status != JobStatus.Failed) return "Only failed jobs can be retried.";
        if (await dbContext.Jobs.AnyAsync(j => j.RetryOfId == job.Id, cancellationToken))
            return "This job was already retried.";

        if (job.ScanRunTaskId.HasValue &&
            !await ScanRunPipeline.TryReopenTaskAsync(dbContext, job.ScanRunTaskId.Value, cancellationToken))
            return "The report of this scan is being generated. Try again when it is finished.";

        dbContext.Jobs.Add(new Job
        {
            ProjectId = job.ProjectId,
            CommandId = job.CommandId,
            CommandUsageId = job.CommandUsageId,
            CommandLine = job.CommandLine,
            RepositoryId = job.RepositoryId,
            ScanRunTaskId = job.ScanRunTaskId,
            CommandScheduleId = job.CommandScheduleId,
            RetryOfId = job.Id
        });

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            return "This job was already retried."; // The unique index on retry_of_id stopped a double click.
        }

        return null;
    }

    /// <summary>Cancels a job no runner has claimed yet. False if it already started.</summary>
    public async Task<bool> CancelAsync(Job job, CancellationToken cancellationToken = default) =>
        job.Status == JobStatus.Queued &&
        await CloseAsync(job, JobStatus.Cancelled, CancelledError, null, cancellationToken);

    /// <summary>Cancels every queued job of a repository or schedule that is being deleted.</summary>
    public async Task CancelQueuedAsync(Guid? repositoryId = null, int? commandScheduleId = null,
        CancellationToken cancellationToken = default)
    {
        var jobs = await dbContext.Jobs
            .Where(j => j.Status == JobStatus.Queued &&
                        ((repositoryId != null && j.RepositoryId == repositoryId) ||
                         (commandScheduleId != null && j.CommandScheduleId == commandScheduleId)))
            .ToListAsync(cancellationToken);
        foreach (var job in jobs) await CancelAsync(job, cancellationToken);
    }

    /// <summary>Fails the jobs whose runner stopped renewing. They are not run again unless someone retries them.</summary>
    public async Task<int> FailExpiredAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var expired = await dbContext.Jobs
            .Where(j => j.Status == JobStatus.Running && j.LeaseExpiresAt < now)
            .ToListAsync(cancellationToken);

        var failed = 0;
        foreach (var job in expired)
            if (await CloseAsync(job, JobStatus.Failed, LostRunnerError, null, cancellationToken))
                failed++;
        return failed;
    }

    /// <summary>
    /// Queues a job for every schedule due after <paramref name="after"/>, up to <paramref name="until"/>.
    /// A schedule whose previous job is still queued or running is skipped. Returns the schedules whose
    /// cron expression is not valid.
    /// </summary>
    public async Task<List<CommandSchedule>> EnqueueDueAsync(DateTime after, DateTime until,
        CancellationToken cancellationToken = default)
    {
        var invalid = new List<CommandSchedule>();
        foreach (var schedule in await dbContext.CommandSchedules.ToListAsync(cancellationToken))
        {
            // One-off commands are queued directly; these come from older versions or data imports.
            if (schedule.CronExpression == "once")
            {
                dbContext.Jobs.Add(Job.FromSchedule(schedule));
                dbContext.CommandSchedules.Remove(schedule);
                await TrySaveAsync(cancellationToken);
                continue;
            }

            if (!CronExpression.TryParse(schedule.CronExpression, out var cron))
            {
                invalid.Add(schedule);
                continue;
            }

            var due = cron.GetOccurrences(after, until, fromInclusive: false, toInclusive: true)
                .Select(occurrence => (DateTime?)occurrence).LastOrDefault();
            if (due == null) continue;
            if (await dbContext.Jobs.AnyAsync(j => j.CommandScheduleId == schedule.Id &&
                    (j.Status == JobStatus.Queued || j.Status == JobStatus.Running), cancellationToken))
                continue;

            var job = Job.FromSchedule(schedule);
            job.CommandScheduleId = schedule.Id;
            job.ScheduledFor = due;
            dbContext.Jobs.Add(job);
            await TrySaveAsync(cancellationToken); // Fails when another API instance queued this occurrence.
        }

        return invalid;
    }

    private Task<Job?> FindHeldAsync(int jobId, int runnerId, CancellationToken cancellationToken) =>
        dbContext.Jobs.FirstOrDefaultAsync(
            j => j.Id == jobId && j.RunnerId == runnerId && j.Status == JobStatus.Running, cancellationToken);

    private async Task<bool> CloseAsync(Job job, string status, string? error, string? commitSha,
        CancellationToken cancellationToken)
    {
        var succeeded = status == JobStatus.Succeeded;
        job.Status = status;
        job.Error = succeeded ? null : error;
        job.FinishedAt = DateTime.UtcNow;
        job.LeaseExpiresAt = null;
        var runId = await ScanRunPipeline.ApplyTaskStatusAsync(dbContext, job.ScanRunTaskId,
            succeeded ? ScanStatus.Succeeded : ScanStatus.Failed, error, commitSha, cancellationToken);

        if (!await TrySaveAsync(cancellationToken)) return false;

        // When this was the last tool to finish, the run moves on to aggregating and reporting.
        if (runId.HasValue) await ScanRunPipeline.AdvanceAsync(dbContext, messageQueue, runId.Value, cancellationToken);
        return true;
    }

    /// <summary>Saves, or discards every pending change and returns false if someone else got there first.</summary>
    private async Task<bool> TrySaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception is DbUpdateConcurrencyException || IsUniqueViolation(exception))
        {
            dbContext.ChangeTracker.Clear();
            return false;
        }
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation };
}
