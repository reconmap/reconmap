using Reconmap.Api.Common.Messaging;
using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Reconmap.Api.Application.Services;

/// <summary>
/// Moves a scan run through the stages that follow its tools:
/// tools → parse (one per tool) → aggregate → report.
/// It is called whenever a tool or a parser finishes, and does nothing until every earlier stage is done.
/// </summary>
public static class ScanRunPipeline
{
    // Tool status updates and parser completions arrive concurrently; one run must not be advanced twice.
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public static async Task AdvanceAsync(AppDbContext dbContext, IMessageQueue messageQueue, int runId,
        CancellationToken cancellationToken = default)
    {
        await Gate.WaitAsync(cancellationToken);
        try
        {
            await AdvanceUnlockedAsync(dbContext, messageQueue, runId, cancellationToken);
        }
        finally
        {
            Gate.Release();
        }
    }

    private static async Task AdvanceUnlockedAsync(AppDbContext dbContext, IMessageQueue messageQueue, int runId,
        CancellationToken cancellationToken)
    {
        // Two tools may have finished at the same time, each request having read the other tool as still running.
        // Whoever gets here last must see both, so anything read before entering the gate is read again.
        foreach (var entry in dbContext.ChangeTracker.Entries().Where(e => e.Entity is ScanRun or ScanRunTask).ToList())
            await entry.ReloadAsync(cancellationToken);

        var run = await dbContext.ScanRuns.Include(r => r.Tasks)
            .FirstOrDefaultAsync(r => r.Id == runId, cancellationToken);
        if (run == null) return;

        run.RecomputeStatus();
        await dbContext.SaveChangesAsync(cancellationToken);

        if (run.AggregateStatus != ScanStatus.Pending) return;
        if (run.Tasks.Count == 0 || run.Tasks.Any(t => !ScanStatus.IsTerminal(t.Status))) return;

        // The runner uploads a tool's output before it reports the tool as done, so a finished
        // tool whose parse never started either failed or produced no output to parse.
        foreach (var task in run.Tasks.Where(t => t.ParseStatus == ScanStatus.Pending))
            task.ParseStatus = ScanStatus.Skipped;

        if (run.Tasks.Any(t => !ScanStatus.IsTerminal(t.ParseStatus)))
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return;
        }

        var parsed = run.Tasks.Where(t => t.ParseStatus == ScanStatus.Succeeded).ToList();
        if (parsed.Count == 0)
        {
            run.AggregateStatus = ScanStatus.Skipped;
            run.ReportStatus = ScanStatus.Skipped;
            run.ReportError = "No tool output was parsed, so there is nothing to report.";
            await dbContext.SaveChangesAsync(cancellationToken);
            return;
        }

        run.AssetsFound = parsed.Sum(t => t.AssetsFound ?? 0);
        run.FindingsFound = parsed.Sum(t => t.FindingsFound ?? 0);
        run.AggregateStatus = ScanStatus.Succeeded;

        var templateId = await FindReportTemplateIdAsync(dbContext, cancellationToken);
        if (templateId == null)
        {
            run.ReportStatus = ScanStatus.Skipped;
            run.ReportError = "No report template is available.";
            await dbContext.SaveChangesAsync(cancellationToken);
            return;
        }

        var report = new Report
        {
            ProjectId = run.ProjectId,
            CreatedById = run.CreatedById,
            IsTemplate = false,
            VersionName = Truncate($"Scan #{run.Id}", 50),
            VersionDescription = Truncate($"Generated automatically after the scan of {run.Target}", 300)
        };
        dbContext.Reports.Add(report); // assigns the report's id
        run.ReportId = report.Id;
        run.ReportStatus = ScanStatus.Queued;
        await dbContext.SaveChangesAsync(cancellationToken);

        await messageQueue.PublishAsync("report-generation", new ReportGenerationJob
        {
            ReportId = report.Id,
            ProjectId = run.ProjectId,
            ReportTemplateId = templateId.Value,
            CreatedByUserId = run.CreatedById,
            ScanRunId = run.Id
        });
    }

    /// <summary>The oldest template, i.e. the default one shipped with Reconmap unless it was deleted.</summary>
    private static async Task<Guid?> FindReportTemplateIdAsync(AppDbContext dbContext, CancellationToken cancellationToken)
    {
        var templateIds = dbContext.Attachments.Where(a => a.ParentType == "report").Select(a => a.ParentId);
        return await dbContext.Reports.AsNoTracking()
            .Where(r => r.IsTemplate && templateIds.Contains(r.Id))
            .OrderBy(r => r.CreatedAt)
            .Select(r => (Guid?)r.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>Records the progress of a scan run's report generation: running, succeeded or failed.</summary>
    public static async Task SetReportStatusAsync(AppDbContext dbContext, int runId, string status, string? error = null,
        CancellationToken cancellationToken = default)
    {
        var run = await dbContext.ScanRuns.FirstOrDefaultAsync(r => r.Id == runId, cancellationToken);
        if (run == null) return;

        run.ReportStatus = status;
        run.ReportError = error;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Applies a job's progress to its scan task and run, without saving. Returns the run's id, or null when the
    /// job is not part of a scan.
    /// </summary>
    public static async Task<int?> ApplyTaskStatusAsync(AppDbContext dbContext, int? taskId, string status,
        string? error = null, string? commitSha = null, CancellationToken cancellationToken = default)
    {
        if (taskId == null) return null;
        var task = await dbContext.ScanRunTasks.FirstOrDefaultAsync(t => t.Id == taskId, cancellationToken);
        if (task == null) return null;

        task.Status = status;
        task.Error = status == ScanStatus.Failed ? error : null;
        if (status == ScanStatus.Running) task.StartedAt = DateTime.UtcNow;
        else task.FinishedAt = DateTime.UtcNow;

        commitSha = NormalizeCommitSha(commitSha);
        if (commitSha != null) task.CommitSha = commitSha;

        var run = await dbContext.ScanRuns.Include(r => r.Tasks).FirstAsync(r => r.Id == task.ScanRunId, cancellationToken);
        run.RecomputeStatus();

        if (commitSha != null && status == ScanStatus.Succeeded && run.RepositoryId.HasValue)
        {
            var repository = await dbContext.ProjectRepositories
                .FirstOrDefaultAsync(r => r.Id == run.RepositoryId.Value, cancellationToken);
            if (repository != null)
            {
                repository.LastScannedCommit = commitSha;
                repository.LastScannedAt = DateTime.UtcNow;
            }
        }

        return run.Id;
    }

    /// <summary>
    /// Puts a failed task back in the queue and the later stages back to waiting, without saving, so the run is
    /// aggregated and reported on again. Returns false while the run's report is being generated.
    /// </summary>
    public static async Task<bool> TryReopenTaskAsync(AppDbContext dbContext, int taskId, CancellationToken cancellationToken = default)
    {
        var run = await dbContext.ScanRuns.Include(r => r.Tasks)
            .FirstAsync(r => r.Tasks.Any(t => t.Id == taskId), cancellationToken);
        if (run.ReportStatus is ScanStatus.Queued or ScanStatus.Running) return false;

        var task = run.Tasks.Single(t => t.Id == taskId);
        task.Status = ScanStatus.Queued;
        task.Error = null;
        task.StartedAt = null;
        task.FinishedAt = null;
        task.ParseStatus = ScanStatus.Pending;
        task.ParseError = null;
        task.AssetsFound = null;
        task.FindingsFound = null;

        run.AggregateStatus = ScanStatus.Pending;
        run.AssetsFound = null;
        run.FindingsFound = null;
        run.ReportStatus = ScanStatus.Pending;
        run.ReportId = null;
        run.ReportError = null;
        run.RecomputeStatus();
        return true;
    }

    private static string? NormalizeCommitSha(string? sha)
    {
        if (string.IsNullOrWhiteSpace(sha)) return null;
        sha = sha.Trim().ToLowerInvariant();
        return sha.Length is >= 7 and <= 64 && sha.All(Uri.IsHexDigit) ? sha : null;
    }

    /// <summary>Records that a scan task's output was handed to the parser.</summary>
    public static void MarkParseQueued(ScanRunTask task)
    {
        task.ParseStatus = ScanStatus.Queued;
        task.ParseError = null;
    }

    /// <summary>Records the progress of a scan task's parse, and advances the run once it is done.</summary>
    public static async Task SetParseStatusAsync(AppDbContext dbContext, IMessageQueue messageQueue, int taskId,
        string status, int? assetsFound = null, int? findingsFound = null, string? error = null,
        CancellationToken cancellationToken = default)
    {
        var task = await dbContext.ScanRunTasks.FirstOrDefaultAsync(t => t.Id == taskId, cancellationToken);
        if (task == null) return;

        task.ParseStatus = status;
        task.ParseError = error;
        if (status == ScanStatus.Succeeded)
        {
            task.AssetsFound = assetsFound;
            task.FindingsFound = findingsFound;
        }
        await dbContext.SaveChangesAsync(cancellationToken);

        if (ScanStatus.IsTerminal(status))
            await AdvanceAsync(dbContext, messageQueue, task.ScanRunId, cancellationToken);
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
