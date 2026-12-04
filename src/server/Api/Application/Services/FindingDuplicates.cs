using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Reconmap.Api.Application.Services;

/// <summary>
/// Tells whether a parsed finding repeats one already stored, or one earlier in the same batch.
/// A finding is identified by project, asset and summary, whatever its status, like the
/// <c>finding (project_id, asset_id, summary)</c> unique constraint: a finding that was closed or
/// fixed is not added again when a later scan reports it.
/// </summary>
public sealed class FindingDuplicates(AppDbContext dbContext)
{
    private readonly HashSet<(Guid? ProjectId, Guid? AssetId, string Summary)> _seen = [];

    public async Task<bool> IsDuplicateAsync(Finding finding)
    {
        if (!_seen.Add((finding.ProjectId, finding.AssetId, finding.Summary))) return true;

        return await dbContext.Findings.AnyAsync(f =>
            f.ProjectId == finding.ProjectId &&
            f.AssetId == finding.AssetId &&
            f.Summary == finding.Summary);
    }
}
