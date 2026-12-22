using Cronos;
using Reconmap.Api.Application.Commands;
using Reconmap.Api.Application.Services;
using Reconmap.Api.Common.Extensions;
using Reconmap.Api.Domain.AuditActions;
using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using System.Linq;

namespace Reconmap.Api.Controllers;

[Route("api/commands")]
[ApiController]
public class CommandSchedulesController(AppDbContext dbContext, JobService jobService)
    : ControllerBase
{
    [HttpGet("schedules")]
    public async Task<IActionResult> GetAll()
    {
        var page = await dbContext.CommandSchedules
            .Include(s => s.Project)
            .AsNoTracking()
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync();

        foreach (var schedule in page)
        {
            if (!string.IsNullOrEmpty(schedule.CommandId))
            {
                var cmdDef = CommandDiscovery.FindById(schedule.CommandId);
                if (cmdDef != null)
                {
                    schedule.Command = cmdDef.ToEntity();
                }
            }
            if (!string.IsNullOrEmpty(schedule.CommandUsageId))
            {
                var usageDef = CommandDiscovery.FindUsageById(schedule.CommandUsageId);
                if (usageDef != null)
                {
                    schedule.CommandUsage = usageDef.ToEntity();
                }
            }
        }

        return Ok(page);
    }

    [HttpGet("{commandId}/schedules")]
    public async Task<IActionResult> GetMany(string commandId)
    {
        var page = await dbContext.CommandSchedules
            .Where(s => s.CommandId == commandId)
            .AsNoTracking()
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync();

        foreach (var schedule in page)
        {
            if (!string.IsNullOrEmpty(schedule.CommandId))
            {
                var cmdDef = CommandDiscovery.FindById(schedule.CommandId);
                if (cmdDef != null)
                {
                    schedule.Command = cmdDef.ToEntity();
                }
            }
            if (!string.IsNullOrEmpty(schedule.CommandUsageId))
            {
                var usageDef = CommandDiscovery.FindUsageById(schedule.CommandUsageId);
                if (usageDef != null)
                {
                    schedule.CommandUsage = usageDef.ToEntity();
                }
            }
        }

        return Ok(page);
    }

    [HttpPost("{commandId}/schedules")]
    public async Task<IActionResult> CreateOne(string commandId, [FromBody] CommandSchedule commandSchedule)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        commandSchedule.CommandId = commandId;
        commandSchedule.CreatedById = HttpContext.GetCurrentUser()!.Id;
        // Repository clones are only scheduled through POST /api/repositories/{id}/scans, which checks project access.
        commandSchedule.RepositoryId = null;

        if (commandSchedule.CronExpression == "once")
            dbContext.Jobs.Add(Job.FromSchedule(commandSchedule));
        else if (CronExpression.TryParse(commandSchedule.CronExpression, out _))
            dbContext.CommandSchedules.Add(commandSchedule);
        else
            return BadRequest("The cron expression is not valid.");

        await dbContext.SaveChangesAsync();

        return Created();
    }

    [HttpDelete("{commandId}/schedules/{id:int}")]
    [Audit(AuditActions.Deleted, "Command Schedule")]
    public async Task<IActionResult> DeleteOne(string commandId, int id)
    {
        if (!await dbContext.CommandSchedules.AnyAsync(n => n.CommandId == commandId && n.Id == id)) return NotFound();

        // Before the delete, which unlinks the schedule's jobs from it.
        await jobService.CancelQueuedAsync(commandScheduleId: id);
        var deleteCount = await dbContext.CommandSchedules
            .Where(n => n.CommandId == commandId && n.Id == id)
            .ExecuteDeleteAsync();

        if (deleteCount == 0) return NotFound();

        HttpContext.Items["AuditData"] = new { id };

        return NoContent();
    }
}
