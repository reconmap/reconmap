using Reconmap.Api.Application.Commands;
using Reconmap.Api.Application.Services;
using Reconmap.Api.Common.Extensions;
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

[Route("api/scans")]
[ApiController]
public class ScanRunsController(
    AppDbContext dbContext,
    IToolRecommendationService recommendationService)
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
        await AddLatestJobsAsync(run.Tasks);
        return Ok(run);
    }

    private async Task AddLatestJobsAsync(List<ScanRunTask> tasks)
    {
        var taskIds = tasks.Select(t => (int?)t.Id).ToList();
        var jobs = await dbContext.Jobs.AsNoTracking()
            .Where(j => taskIds.Contains(j.ScanRunTaskId))
            .OrderBy(j => j.Id)
            .Select(j => new
            {
                j.Id,
                j.ScanRunTaskId,
                RunnerName = dbContext.Runners.Where(r => r.Id == j.RunnerId).Select(r => r.Name).FirstOrDefault()
            })
            .ToListAsync();

        foreach (var task in tasks)
        {
            var job = jobs.LastOrDefault(j => j.ScanRunTaskId == task.Id);
            task.JobId = job?.Id;
            task.RunnerName = job?.RunnerName;
        }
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
}
