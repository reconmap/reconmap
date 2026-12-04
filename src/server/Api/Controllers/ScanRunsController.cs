using Reconmap.Api.Application.Commands;
using Reconmap.Api.Application.Services;
using Reconmap.Api.Common.Extensions;
using Reconmap.Api.Common.Messaging;
using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Reconmap.Api.Controllers;

public class CreateScanRunRequest
{
    public Guid ProjectId { get; set; }
    public string Target { get; set; } = string.Empty;
    public string TargetType { get; set; } = string.Empty;
    public string Objective { get; set; } = ScanObjectives.FullReconnaissance;
}

public class UpdateScanRunTaskStatusRequest
{
    public string Status { get; set; } = string.Empty;
    public string? Error { get; set; }

    /// <summary>For repository scans: the commit the runner checked out.</summary>
    public string? CommitSha { get; set; }
}

[Route("api/scans")]
[ApiController]
public class ScanRunsController(
    AppDbContext dbContext,
    IToolRecommendationService recommendationService,
    IMessageQueue messageQueue)
    : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetMany([FromQuery] Guid? projectId, [FromQuery] int limit = 20)
    {
        var query = dbContext.ScanRuns.Include(r => r.Tasks).AsNoTracking();
        if (projectId.HasValue) query = query.Where(r => r.ProjectId == projectId.Value);

        var runs = await query
            .OrderByDescending(r => r.Id)
            .Take(Math.Clamp(limit, 1, 100))
            .ToListAsync();

        runs.ForEach(r => r.Tasks = r.Tasks.OrderBy(t => t.Position).ToList());

        return Ok(runs);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetOne(int id)
    {
        var run = await dbContext.ScanRuns.Include(r => r.Tasks).AsNoTracking().FirstOrDefaultAsync(r => r.Id == id);
        if (run == null) return NotFound();

        run.Tasks = run.Tasks.OrderBy(t => t.Position).ToList();
        return Ok(run);
    }

    [HttpPost]
    public async Task<IActionResult> CreateOne([FromBody] CreateScanRunRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Target)) return BadRequest("A target is required.");
        if (!await dbContext.Projects.AnyAsync(p => p.Id == request.ProjectId)) return BadRequest("Project not found.");

        var result = await ScanRunScheduler.ScheduleAsync(dbContext, recommendationService, new ScanRunSpec
        {
            ProjectId = request.ProjectId,
            CreatedById = HttpContext.GetCurrentUser()!.Id,
            Target = request.Target.Trim(),
            TargetType = request.TargetType,
            Objective = request.Objective
        });

        if (result.Run == null) return UnprocessableEntity(new { message = result.Error });
        var run = result.Run;

        return Created($"/api/scans/{run.Id}", run);
    }

    /// <summary>
    /// Called by the runner as it starts and finishes a scan task.
    /// </summary>
    [HttpPost("tasks/{taskId:int}/status")]
    public async Task<IActionResult> UpdateTaskStatus(int taskId, [FromBody] UpdateScanRunTaskStatusRequest request)
    {
        if (!ScanStatus.TaskStatuses.Contains(request.Status)) return BadRequest("Invalid status.");

        var task = await dbContext.ScanRunTasks.FirstOrDefaultAsync(t => t.Id == taskId);
        if (task == null) return NotFound();

        task.Status = request.Status;
        task.Error = request.Status == ScanStatus.Failed ? request.Error : null;
        if (request.Status == ScanStatus.Running) task.StartedAt = DateTime.UtcNow;
        if (request.Status is ScanStatus.Succeeded or ScanStatus.Failed) task.FinishedAt = DateTime.UtcNow;

        var commitSha = NormalizeCommitSha(request.CommitSha);
        if (commitSha != null) task.CommitSha = commitSha;

        var run = await dbContext.ScanRuns.Include(r => r.Tasks).FirstAsync(r => r.Id == task.ScanRunId);
        run.RecomputeStatus();

        if (commitSha != null && request.Status == ScanStatus.Succeeded && run.RepositoryId.HasValue)
        {
            var repository = await dbContext.ProjectRepositories.FirstOrDefaultAsync(r => r.Id == run.RepositoryId.Value);
            if (repository != null)
            {
                repository.LastScannedCommit = commitSha;
                repository.LastScannedAt = DateTime.UtcNow;
            }
        }

        await dbContext.SaveChangesAsync();

        // When this was the last tool to finish, the run moves on to aggregating and reporting.
        await ScanRunPipeline.AdvanceAsync(dbContext, messageQueue, run.Id);

        return NoContent();
    }

    private static string? NormalizeCommitSha(string? sha)
    {
        if (string.IsNullOrWhiteSpace(sha)) return null;
        sha = sha.Trim().ToLowerInvariant();
        return sha.Length is >= 7 and <= 64 && sha.All(Uri.IsHexDigit) ? sha : null;
    }
}
