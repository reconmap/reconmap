using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace Reconmap.Api.Domain.Entities;

public static class RepositoryAuthTypes
{
    /// <summary>Public repository: clone without credentials.</summary>
    public const string None = "none";

    /// <summary>Token stored (encrypted) on the server and handed to the runner at clone time.</summary>
    public const string Token = "token";

    /// <summary>The runner host's own git configuration (SSH keys, credential helper) is used.</summary>
    public const string Runner = "runner";

    public static readonly string[] All = [None, Token, Runner];
}

/// <summary>
/// A source code repository attached to a project. Each one is mirrored by an asset of type
/// <c>repository</c>, so findings from code scans hang off it in the asset tree.
/// </summary>
[Table("project_repository")]
public class ProjectRepository : TimestampedEntity
{
    [Key] public Guid Id { get; set; }

    [Required] public Guid ProjectId { get; set; }

    public Guid AssetId { get; set; }

    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    public string Url { get; set; } = string.Empty;

    [MaxLength(200)]
    public string? DefaultBranch { get; set; }

    /// <summary>github, gitlab, bitbucket, azure or generic; inferred from the URL.</summary>
    [MaxLength(20)]
    public string Provider { get; set; } = "generic";

    [MaxLength(20)]
    public string AuthType { get; set; } = RepositoryAuthTypes.None;

    [MaxLength(200)]
    public string? AuthUsername { get; set; }

    /// <summary>Data Protection ciphertext. Never serialised.</summary>
    [JsonIgnore]
    public string? AuthToken { get; set; }

    [NotMapped]
    public bool HasToken => !string.IsNullOrEmpty(AuthToken);

    [MaxLength(64)]
    public string? LastScannedCommit { get; set; }

    [Column(TypeName = "timestamptz")]
    public DateTime? LastScannedAt { get; set; }
}
