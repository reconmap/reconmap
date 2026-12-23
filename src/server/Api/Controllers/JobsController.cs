using Reconmap.Api.Application.Services;
using Reconmap.Api.Domain.AuditActions;
using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;
using Reconmap.Api.Infrastructure.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Reconmap.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
public class JobsController(AppDbContext dbContext, JobService jobService, IRequestAccessScope accessScope) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetMany([FromQuery] int? runnerId, [FromQuery] string? status, [FromQuery] int limit = 20)
    {
        if (!string.IsNullOrEmpty(status) && !JobStatus.All.Contains(status)) return BadRequest("Invalid status.");

        var projectIds = accessScope.IsPrivileged ? null : await accessScope.MemberProjectIdsAsync();
        return Ok(await jobService.ListAsync(runnerId, status, projectIds, limit));
    }

    [HttpPost("{id:int}/retry")]
    [Audit("Retried", "Job")]
    public async Task<IActionResult> Retry(int id)
    {
        var job = await FindAccessibleAsync(id);
        if (job == null) return NotFound();

        var error = await jobService.RetryAsync(job);
        if (error != null) return Conflict(new { message = error });

        HttpContext.Items["AuditData"] = new { id };
        return NoContent();
    }

    /// <summary>Cancels a job that no runner has started yet.</summary>
    [HttpPost("{id:int}/cancel")]
    [Audit("Cancelled", "Job")]
    public async Task<IActionResult> Cancel(int id)
    {
        var job = await FindAccessibleAsync(id);
        if (job == null) return NotFound();

        if (!await jobService.CancelAsync(job)) return Conflict(new { message = "Only queued jobs can be cancelled." });

        HttpContext.Items["AuditData"] = new { id };
        return NoContent();
    }

    private async Task<Job?> FindAccessibleAsync(int id)
    {
        var job = await dbContext.Jobs.FirstOrDefaultAsync(j => j.Id == id);
        return job != null && await accessScope.CanAccessProjectAsync(job.ProjectId) ? job : null;
    }
}
