using Reconmap.Api.Application.Services;
using Reconmap.Api.Common.Extensions;
using Reconmap.Api.Domain.AuditActions;
using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;
using Reconmap.Api.Infrastructure.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Reconmap.Api.Controllers;

/// <summary>A job handed to a runner, which must renew its lease before <c>LeaseSeconds</c> pass.</summary>
public sealed record ClaimedJob(int Id, string? CommandLine, string? CommandUsageId, Guid? ProjectId,
    Guid? RepositoryId, int? ScanRunTaskId, int LeaseSeconds);

public sealed class JobResultRequest
{
    /// <summary>"succeeded" or "failed".</summary>
    public string Status { get; set; } = string.Empty;

    public string? Error { get; set; }

    /// <summary>For repository scans: the commit the runner checked out.</summary>
    public string? CommitSha { get; set; }
}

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

    /// <summary>Called by runners to get their next job. Returns 204 when nothing is queued.</summary>
    [HttpPost("claim")]
    public async Task<IActionResult> Claim()
    {
        var runner = await FindCallingRunnerAsync();
        if (runner == null) return Forbid();

        var job = await jobService.ClaimAsync(runner.Id);
        if (job == null) return NoContent();

        return Ok(new ClaimedJob(job.Id, job.CommandLine, job.CommandUsageId, job.ProjectId, job.RepositoryId,
            job.ScanRunTaskId, (int)JobService.LeaseDuration.TotalSeconds));
    }

    /// <summary>
    /// Called by the runner while it runs a job. Returns 409 when the job is no longer its own, and it must stop.
    /// </summary>
    [HttpPost("{id:int}/lease")]
    public async Task<IActionResult> RenewLease(int id)
    {
        var runner = await FindCallingRunnerAsync();
        if (runner == null) return Forbid();

        return await jobService.RenewAsync(id, runner.Id) ? NoContent() : Conflict();
    }

    /// <summary>Called by the runner when a job ends. Returns 409 when the job is no longer its own.</summary>
    [HttpPost("{id:int}/result")]
    public async Task<IActionResult> ReportResult(int id, [FromBody] JobResultRequest request)
    {
        if (request.Status is not (JobStatus.Succeeded or JobStatus.Failed)) return BadRequest("Invalid status.");

        var runner = await FindCallingRunnerAsync();
        if (runner == null) return Forbid();

        var recorded = await jobService.FinishAsync(id, runner.Id, request.Status == JobStatus.Succeeded, request.Error,
            request.CommitSha);
        return recorded ? NoContent() : Conflict();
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

    private async Task<Runner?> FindCallingRunnerAsync()
    {
        var clientId = HttpContext.GetRunnerClientId();
        return clientId == null ? null : await dbContext.Runners.AsNoTracking().FirstOrDefaultAsync(r => r.ClientId == clientId);
    }
}
