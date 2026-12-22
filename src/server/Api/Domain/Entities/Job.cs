using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Reconmap.Api.Domain.Entities;

public static class JobStatus
{
    public const string Queued = "queued";
    public const string Running = "running";
    public const string Succeeded = "succeeded";
    public const string Failed = "failed";
    public const string Cancelled = "cancelled";

    public static readonly string[] All = [Queued, Running, Succeeded, Failed, Cancelled];
}

/// <summary>
/// One execution of a command. A runner claims a queued job and holds it through a lease it must keep renewing;
/// if the lease expires, the runner is considered lost and the job fails.
/// </summary>
/// <remarks>
/// Status and lease are concurrency tokens, so two runners cannot claim the same job, and a job cannot be
/// failed as lost at the moment its runner renews it.
/// </remarks>
[Table("job")]
public class Job : CreationTimestampedEntity
{
    [Key] public int Id { get; set; }

    [ConcurrencyCheck] [MaxLength(20)] public string Status { get; set; } = JobStatus.Queued;

    public Guid? ProjectId { get; set; }

    [MaxLength(100)] public string? CommandId { get; set; }

    [MaxLength(100)] public string? CommandUsageId { get; set; }

    [MaxLength(1000)] public string? CommandLine { get; set; }

    /// <summary>When set, the runner clones this repository and runs the command inside the clone.</summary>
    public Guid? RepositoryId { get; set; }

    /// <summary>The scan task this job runs, if it is part of a scan.</summary>
    public int? ScanRunTaskId { get; set; }

    /// <summary>The recurring schedule that created this job, if any.</summary>
    public int? CommandScheduleId { get; set; }

    /// <summary>When the schedule was due. Unique per schedule, so an occurrence never creates two jobs.</summary>
    [Column(TypeName = "timestamptz")] public DateTime? ScheduledFor { get; set; }

    /// <summary>The failed job this one repeats.</summary>
    public int? RetryOfId { get; set; }

    public int? RunnerId { get; set; }

    [ConcurrencyCheck] [Column(TypeName = "timestamptz")] public DateTime? LeaseExpiresAt { get; set; }

    public string? Error { get; set; }

    [Column(TypeName = "timestamptz")] public DateTime? StartedAt { get; set; }

    [Column(TypeName = "timestamptz")] public DateTime? FinishedAt { get; set; }

    public static Job FromSchedule(CommandSchedule schedule) => new()
    {
        ProjectId = schedule.ProjectId,
        CommandId = schedule.CommandId,
        CommandUsageId = schedule.CommandUsageId,
        CommandLine = schedule.ArgumentValues,
        RepositoryId = schedule.RepositoryId,
        ScanRunTaskId = schedule.ScanRunTaskId
    };
}
