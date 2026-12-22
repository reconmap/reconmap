using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Reconmap.Api.Domain.Entities;

public static class ScanStatus
{
    public const string Queued = "queued";
    public const string Running = "running";
    public const string Succeeded = "succeeded";
    public const string Failed = "failed";
    public const string Partial = "partial";

    /// <summary>A pipeline stage that has not started because it is waiting for earlier stages.</summary>
    public const string Pending = "pending";

    /// <summary>A pipeline stage that did not apply (e.g. the tool failed, or there was nothing to parse).</summary>
    public const string Skipped = "skipped";

    public static bool IsTerminal(string status) => status is Succeeded or Failed or Skipped;

}

[Table("scan_run")]
public class ScanRun : TimestampedEntity
{
    [Key] public int Id { get; set; }

    public Guid ProjectId { get; set; }

    public int? CreatedById { get; set; }

    [MaxLength(500)] public string Target { get; set; } = string.Empty;

    [MaxLength(30)] public string TargetType { get; set; } = string.Empty;

    [MaxLength(100)] public string Objective { get; set; } = string.Empty;

    public string? Strategy { get; set; }

    [MaxLength(20)] public string Status { get; set; } = ScanStatus.Queued;

    public Guid? RepositoryId { get; set; }

    /// <summary>Status of the stage that totals what the parsers found, once every tool output is parsed.</summary>
    [MaxLength(20)] public string AggregateStatus { get; set; } = ScanStatus.Pending;

    /// <summary>New assets added by all parsers, set by the aggregate stage.</summary>
    public int? AssetsFound { get; set; }

    /// <summary>New findings added by all parsers, set by the aggregate stage.</summary>
    public int? FindingsFound { get; set; }

    /// <summary>Status of the stage that generates the run's report.</summary>
    [MaxLength(20)] public string ReportStatus { get; set; } = ScanStatus.Pending;

    public Guid? ReportId { get; set; }

    public string? ReportError { get; set; }

    public List<ScanRunTask> Tasks { get; set; } = [];

    /// <summary>
    /// Derives the run status from the statuses of its tasks.
    /// </summary>
    public void RecomputeStatus()
    {
        if (Tasks.Count == 0) return;

        if (Tasks.Any(t => t.Status is ScanStatus.Queued or ScanStatus.Running))
        {
            Status = Tasks.Any(t => t.Status != ScanStatus.Queued) ? ScanStatus.Running : ScanStatus.Queued;
            return;
        }

        var failed = Tasks.Count(t => t.Status == ScanStatus.Failed);
        Status = failed == 0 ? ScanStatus.Succeeded : failed == Tasks.Count ? ScanStatus.Failed : ScanStatus.Partial;
    }
}

[Table("scan_run_task")]
public class ScanRunTask
{
    [Key] public int Id { get; set; }

    public int ScanRunId { get; set; }

    public int Position { get; set; }

    [MaxLength(100)] public string CommandId { get; set; } = string.Empty;

    [MaxLength(200)] public string CommandName { get; set; } = string.Empty;

    [MaxLength(100)] public string CommandUsageId { get; set; } = string.Empty;

    [MaxLength(500)] public string? ExecutablePath { get; set; }

    [MaxLength(1000)] public string? Arguments { get; set; }

    public string? Rationale { get; set; }

    /// <summary>True when the AI adapted the catalog example's arguments.</summary>
    public bool ArgumentsAdapted { get; set; }

    [MaxLength(20)] public string Status { get; set; } = ScanStatus.Queued;

    public string? Error { get; set; }

    [Column(TypeName = "timestamptz")] public DateTime? StartedAt { get; set; }

    [Column(TypeName = "timestamptz")] public DateTime? FinishedAt { get; set; }

    /// <summary>The commit the runner scanned, for repository scans.</summary>
    [MaxLength(64)] public string? CommitSha { get; set; }

    /// <summary>The latest job that ran this task. Only filled in when a single scan is requested.</summary>
    [NotMapped] public int? JobId { get; set; }

    /// <summary>The runner of that job, once one has claimed it.</summary>
    [NotMapped] public string? RunnerName { get; set; }

    /// <summary>Status of parsing this task's output into assets and findings.</summary>
    [MaxLength(20)] public string ParseStatus { get; set; } = ScanStatus.Pending;

    public string? ParseError { get; set; }

    /// <summary>New assets the parser added to the project.</summary>
    public int? AssetsFound { get; set; }

    /// <summary>New findings the parser added to the project (duplicates of open findings are not counted).</summary>
    public int? FindingsFound { get; set; }
}
