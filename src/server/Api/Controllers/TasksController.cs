using System.Text.Json;
using Reconmap.Api.Application.Services;
using Reconmap.Api.Common.Extensions;
using Reconmap.Api.Domain.AuditActions;
using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;
using Reconmap.Api.Infrastructure.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Reconmap.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
public class TasksController(AppDbContext dbContext, ITaskService taskService, IRequestAccessScope accessScope)
    : AppController(dbContext)
{
    [HttpPost]
    [Audit(AuditActions.Created, "Task")]
    public async Task<IActionResult> CreateOne(ProjectTask task)
    {
        task.CreatedById = HttpContext.GetCurrentUser()!.Id;
        dbContext.Tasks.Add(task);
        await dbContext.SaveChangesAsync();

        HttpContext.Items["AuditData"] = new { id = task.Id };

        return CreatedAtAction(nameof(GetOne), new { id = task.Id }, task);
    }

    [HttpPut("{id:guid}")]
    [Audit(AuditActions.Updated, "Task")]
    public async Task<IActionResult> UpdateOne(Guid id, ProjectTask requestModel)
    {
        var dbModel = await dbContext.Tasks.FindAsync(id);
        if (dbModel == null) return NotFound();

        // The authorisation filter only sees the task's current project, not the body,
        // so moving it to another project is checked here against the target project.
        if (requestModel.ProjectId != dbModel.ProjectId && !await accessScope.CanAccessProjectAsync(requestModel.ProjectId))
            return Forbid();

        dbContext.Entry(dbModel).CurrentValues.SetValues(requestModel);
        dbContext.Entry(dbModel).Property(x => x.Id).IsModified = false;
        // Authorship cannot be changed through this endpoint.
        dbContext.Entry(dbModel).Property(x => x.CreatedById).IsModified = false;

        await dbContext.SaveChangesAsync();

        HttpContext.Items["AuditData"] = new { id };

        return Ok(dbModel);
    }

    [HttpGet]
    public async Task<IActionResult> GetMany([FromQuery] int? limit,
        [FromQuery] Guid? projectId,
        [FromQuery] string? priority,
        [FromQuery] string? status,
        [FromQuery] string? keywords,
        [FromQuery] int? assignedToId = null,
        [FromQuery] int? projectIsArchived = null)
    {
        var tasks = await taskService.GetManyAsync(new TaskFilter(
            limit, projectId, priority, status, keywords, assignedToId, projectIsArchived));
        return Ok(tasks);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOne(Guid id)
    {
        var existing = await dbContext.Tasks
            .Include(t => t.CreatedBy)
            .Include(t => t.AssignedTo)
            .FirstOrDefaultAsync(t => t.Id == id);
        if (existing == null) return NotFound();

        return Ok(existing);
    }

    [HttpDelete("{id:guid}")]
    [Audit(AuditActions.Deleted, "Task")]
    public async Task<IActionResult> DeleteOne(Guid id)
    {
        var deleteCount = await dbContext.Tasks
            .Where(n => n.Id == id)
            .ExecuteDeleteAsync();

        if (deleteCount == 0) return NotFound();

        HttpContext.Items["AuditData"] = new { id };

        return NoContent();
    }

    [HttpPatch]
    public async Task<IActionResult> PatchMany(
        [FromHeader(Name = "Bulk-Operation")] string operation,
        [FromBody] JsonElement body)
    {
        var ids = body.GetProperty("ids")
            .EnumerateArray()
            .Select(e => e.GetGuid())
            .ToList();

        switch (operation)
        {
            case "UPDATE":
                var status = body.GetProperty("newStatus").GetString();

                await dbContext.Tasks
                    .Where(t => ids.Contains(t.Id))
                    .ExecuteUpdateAsync(u => u.SetProperty(
                        t => t.Status,
                        t => status
                    ));

                break;

            case "DELETE":
                await dbContext.Tasks
                    .Where(t => ids.Contains(t.Id))
                    .ExecuteDeleteAsync();

                break;

            default:
                return BadRequest(new { message = "Unknown bulk operation." });
        }

        return Accepted();
    }
}
