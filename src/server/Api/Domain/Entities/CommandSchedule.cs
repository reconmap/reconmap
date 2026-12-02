using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Reconmap.Api.Domain.Entities;

[Table("command_schedule")]
public class CommandSchedule : TimestampedEntity
{
    [Key]public int Id { get; set; }

    public int? CreatedById { get; set; }

    [ForeignKey(nameof(CreatedById))]
    public User? CreatedBy { get; set; }

    public string? CommandId { get; set; }

    public string? CommandUsageId { get; set; }

    [NotMapped]
    public Command? Command { get; set; }

    [NotMapped]
    public CommandUsage? CommandUsage { get; set; }

    public Guid? ProjectId { get; set; }

    [ForeignKey(nameof(ProjectId))]
    public Project? Project { get; set; }

    [MaxLength(1000)]
    public string? ArgumentValues { get; set; }

    public int? ScanRunTaskId { get; set; }

    /// <summary>When set, the runner clones this repository and runs the command inside the clone.</summary>
    public Guid? RepositoryId { get; set; }

    [Required]
    [MaxLength(60)]
    public string CronExpression { get; set; } = null!;
}