using Reconmap.Api.Application.Services;
using Reconmap.Api.Common;
using Reconmap.Api.Common.Extensions;
using Reconmap.Api.Domain.AuditActions;
using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;
using Reconmap.Api.Infrastructure.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Reconmap.Api.Controllers;

public sealed class CreateRepositoryRequest : IProjectScopedRequest
{
    public Guid ProjectId { get; set; }
    public string Url { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string? DefaultBranch { get; set; }
    public string AuthType { get; set; } = RepositoryAuthTypes.None;
    public string? AuthUsername { get; set; }
    public string? AuthToken { get; set; }
}

public sealed class UpdateRepositoryRequest
{
    public string? Url { get; set; }
    public string? Name { get; set; }
    public string? DefaultBranch { get; set; }
    public string? AuthType { get; set; }
    public string? AuthUsername { get; set; }

    /// <summary>Null or blank keeps the stored token; switching away from token auth removes it.</summary>
    public string? AuthToken { get; set; }
}

public sealed class CreateRepositoryScanRequest
{
    public string Objective { get; set; } = ScanObjectives.CodeAudit;
}

public sealed record RepositoryCloneCredentials(string Url, string? Branch, string AuthType, string? Username, string? Token);

[Route("api/[controller]")]
[ApiController]
public class RepositoriesController(
    AppDbContext dbContext,
    IAssetUpsertService assetUpsertService,
    IRepositoryCredentialService credentialService,
    IToolRecommendationService recommendationService,
    JobService jobService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetMany([FromQuery] Guid projectId)
    {
        var repositories = await dbContext.ProjectRepositories.AsNoTracking()
            .Where(r => r.ProjectId == projectId)
            .OrderBy(r => r.Name)
            .ToListAsync();

        return Ok(repositories);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetOne(Guid id)
    {
        var repository = await dbContext.ProjectRepositories.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id);
        return repository == null ? NotFound() : Ok(repository);
    }

    [HttpPost]
    [Audit(AuditActions.Created, "Repository")]
    public async Task<IActionResult> CreateOne([FromBody] CreateRepositoryRequest request)
    {
        if (!await dbContext.Projects.AnyAsync(p => p.Id == request.ProjectId)) return BadRequest("Project not found.");

        var url = request.Url?.Trim() ?? string.Empty;
        var error = RepositoryUrl.Validate(url) ?? ValidateAuth(request.AuthType, request.AuthToken, hasStoredToken: false, url);
        if (error != null) return BadRequest(error);

        if (await dbContext.ProjectRepositories.AnyAsync(r => r.ProjectId == request.ProjectId && r.Url == url))
            return Conflict("This repository is already attached to the project.");

        var (asset, _) = await assetUpsertService.UpsertAsync(request.ProjectId, null,
            new Asset { Name = url, Type = "repository" }, "repository");

        var repository = new ProjectRepository
        {
            ProjectId = request.ProjectId,
            AssetId = asset.Id,
            Url = url,
            Name = string.IsNullOrWhiteSpace(request.Name) ? RepositoryUrl.DefaultName(url) : request.Name.Trim(),
            DefaultBranch = NullIfBlank(request.DefaultBranch),
            Provider = RepositoryUrl.InferProvider(url),
            AuthType = request.AuthType,
            AuthUsername = request.AuthType == RepositoryAuthTypes.Token ? NullIfBlank(request.AuthUsername) : null,
            AuthToken = request.AuthType == RepositoryAuthTypes.Token ? credentialService.Protect(request.AuthToken!.Trim()) : null
        };

        dbContext.ProjectRepositories.Add(repository);
        await dbContext.SaveChangesAsync();

        HttpContext.Items["AuditData"] = new { id = repository.Id };

        return CreatedAtAction(nameof(GetOne), new { id = repository.Id }, repository);
    }

    [HttpPut("{id:guid}")]
    [Audit(AuditActions.Updated, "Repository")]
    public async Task<IActionResult> UpdateOne(Guid id, [FromBody] UpdateRepositoryRequest request)
    {
        var repository = await dbContext.ProjectRepositories.FirstOrDefaultAsync(r => r.Id == id);
        if (repository == null) return NotFound();

        if (request.Url != null)
        {
            var url = request.Url.Trim();
            var urlError = RepositoryUrl.Validate(url);
            if (urlError != null) return BadRequest(urlError);
            if (url != repository.Url)
            {
                if (await dbContext.ProjectRepositories.AnyAsync(r => r.ProjectId == repository.ProjectId && r.Url == url && r.Id != id))
                    return Conflict("This repository is already attached to the project.");
                repository.Url = url;
                repository.Provider = RepositoryUrl.InferProvider(url);
                var asset = await dbContext.Assets.FirstOrDefaultAsync(a => a.Id == repository.AssetId);
                if (asset != null) asset.Name = url;
            }
        }

        if (request.Name != null)
        {
            var name = request.Name.Trim();
            if (name.Length == 0) return BadRequest("Missing repository name.");
            repository.Name = name;
        }

        if (request.DefaultBranch != null) repository.DefaultBranch = NullIfBlank(request.DefaultBranch);

        var authType = request.AuthType ?? repository.AuthType;
        var keepsToken = request.AuthToken == null && repository.HasToken;
        var authError = ValidateAuth(authType, request.AuthToken, keepsToken, repository.Url);
        if (authError != null) return BadRequest(authError);

        repository.AuthType = authType;
        if (authType == RepositoryAuthTypes.Token)
        {
            if (request.AuthUsername != null) repository.AuthUsername = NullIfBlank(request.AuthUsername);
            if (!string.IsNullOrWhiteSpace(request.AuthToken))
                repository.AuthToken = credentialService.Protect(request.AuthToken.Trim());
        }
        else
        {
            repository.AuthUsername = null;
            repository.AuthToken = null;
        }

        try
        {
            await dbContext.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return Conflict("This repository is already attached to the project.");
        }

        HttpContext.Items["AuditData"] = new { id };

        return Ok(repository);
    }

    [HttpDelete("{id:guid}")]
    [Audit(AuditActions.Deleted, "Repository")]
    public async Task<IActionResult> DeleteOne(Guid id)
    {
        var repository = await dbContext.ProjectRepositories.FirstOrDefaultAsync(r => r.Id == id);
        if (repository == null) return NotFound();

        // Pending clones must not outlive the repository they point at.
        await jobService.CancelQueuedAsync(repositoryId: id);

        dbContext.ProjectRepositories.Remove(repository);
        await dbContext.SaveChangesAsync();

        HttpContext.Items["AuditData"] = new { id };

        return NoContent();
    }

    [HttpPost("{id:guid}/scans")]
    public async Task<IActionResult> CreateScan(Guid id, [FromBody] CreateRepositoryScanRequest? request)
    {
        var repository = await dbContext.ProjectRepositories.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id);
        if (repository == null) return NotFound();

        var result = await ScanRunScheduler.ScheduleAsync(dbContext, recommendationService, new ScanRunSpec
        {
            ProjectId = repository.ProjectId,
            CreatedById = HttpContext.GetCurrentUser()!.Id,
            Target = repository.Url,
            TargetType = "code_repo",
            Objective = string.IsNullOrWhiteSpace(request?.Objective) ? ScanObjectives.CodeAudit : request.Objective,
            RepositoryId = repository.Id
        });

        if (result.Run == null) return UnprocessableEntity(new { message = result.Error });

        return Created($"/api/scans/{result.Run.Id}", result.Run);
    }

    /// <summary>
    /// Called by a runner right before cloning. Only the runner of a running job for the
    /// repository may call it, so tokens are not readable on demand.
    /// </summary>
    [HttpGet("{id:guid}/clone-credentials")]
    public async Task<IActionResult> GetCloneCredentials(Guid id)
    {
        var clientId = HttpContext.GetRunnerClientId();
        if (clientId == null) return Forbid();

        var repository = await dbContext.ProjectRepositories.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id);
        if (repository == null) return NotFound();

        var isRunningJob = await dbContext.Jobs.AnyAsync(j =>
            j.RepositoryId == id && j.Status == JobStatus.Running &&
            dbContext.Runners.Any(r => r.Id == j.RunnerId && r.ClientId == clientId));
        if (!isRunningJob) return Forbid();

        string? token = null;
        if (repository.AuthType == RepositoryAuthTypes.Token && repository.AuthToken != null)
            token = credentialService.Unprotect(repository.AuthToken);

        return Ok(new RepositoryCloneCredentials(repository.Url, repository.DefaultBranch, repository.AuthType,
            repository.AuthType == RepositoryAuthTypes.Token ? repository.AuthUsername : null, token));
    }

    private static string? ValidateAuth(string authType, string? token, bool hasStoredToken, string url)
    {
        if (!RepositoryAuthTypes.All.Contains(authType)) return "Invalid authentication type.";
        if (authType != RepositoryAuthTypes.Token) return null;
        if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return "Token authentication requires an https:// repository URL.";
        if (string.IsNullOrWhiteSpace(token) && !hasStoredToken)
            return "A token is required for token authentication.";
        return null;
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
