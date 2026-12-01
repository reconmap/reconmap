using Reconmap.Api.Application.Services;
using Reconmap.Api.Controllers;
using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace tests.Controllers;

public class TasksControllerUpdateTests
{
    private static readonly Guid ProjectA = TestIds.Of(1);
    private static readonly Guid ProjectB = TestIds.Of(2);
    private static readonly Guid TaskId = TestIds.Of(10);

    private static async Task<AppDbContext> CreateDbWithTaskAsync()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);
        db.Tasks.Add(new ProjectTask { Id = TaskId, ProjectId = ProjectA, CreatedById = 1, Summary = "Original", Priority = "low", Status = "todo" });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return db;
    }

    private static TasksController CreateController(AppDbContext db, TestAccessScope scope) =>
        new(db, new TaskService(db), scope)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

    private static ProjectTask Body(Guid projectId, int? createdById = 1, int? assignedToId = null) => new()
    {
        Id = TaskId, ProjectId = projectId, CreatedById = createdById, AssignedToId = assignedToId,
        Summary = "Edited", Priority = "low", Status = "todo"
    };

    [Fact]
    public async Task UpdateOne_ForbidsMovingTaskToProjectTheCallerCannotAccess()
    {
        using var db = await CreateDbWithTaskAsync();
        var controller = CreateController(db, new TestAccessScope(1, false, ProjectA));

        var result = await controller.UpdateOne(TaskId, Body(ProjectB));

        Assert.IsType<ForbidResult>(result);
        var stored = await db.Tasks.AsNoTracking().SingleAsync(t => t.Id == TaskId);
        Assert.Equal(ProjectA, stored.ProjectId);
        Assert.Equal("Original", stored.Summary);
    }

    [Fact]
    public async Task UpdateOne_AllowsMovingTaskToAnAccessibleProject()
    {
        using var db = await CreateDbWithTaskAsync();
        var controller = CreateController(db, new TestAccessScope(1, false, ProjectA, ProjectB));

        var result = await controller.UpdateOne(TaskId, Body(ProjectB));

        Assert.IsType<OkObjectResult>(result);
        var stored = await db.Tasks.AsNoTracking().SingleAsync(t => t.Id == TaskId);
        Assert.Equal(ProjectB, stored.ProjectId);
    }

    [Fact]
    public async Task UpdateOne_AcceptsUnchangedProjectWithoutCheckingAccess()
    {
        // The dashboard sends the whole task on save; repeating the current project is not a move.
        using var db = await CreateDbWithTaskAsync();
        var controller = CreateController(db, new TestAccessScope(1, false));

        var result = await controller.UpdateOne(TaskId, Body(ProjectA));

        Assert.IsType<OkObjectResult>(result);
        var stored = await db.Tasks.AsNoTracking().SingleAsync(t => t.Id == TaskId);
        Assert.Equal("Edited", stored.Summary);
    }

    [Fact]
    public async Task UpdateOne_IgnoresCreatedByIdAndKeepsAssigneeEditable()
    {
        using var db = await CreateDbWithTaskAsync();
        var controller = CreateController(db, new TestAccessScope(1, false, ProjectA));

        var result = await controller.UpdateOne(TaskId, Body(ProjectA, createdById: 99, assignedToId: 7));

        Assert.IsType<OkObjectResult>(result);
        var stored = await db.Tasks.AsNoTracking().SingleAsync(t => t.Id == TaskId);
        Assert.Equal(1, stored.CreatedById);
        Assert.Equal(7, stored.AssignedToId);
    }
}
