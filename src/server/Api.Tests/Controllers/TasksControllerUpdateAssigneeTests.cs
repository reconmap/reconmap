using System.Text.Json;
using Reconmap.Api.Application.Services;
using Reconmap.Api.Controllers;
using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace tests.Controllers;

public class TasksControllerUpdateAssigneeTests
{
    private static AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new AppDbContext(options);
    }

    [Fact]
    public async Task UpdateOne_ClearsAssigneeWhenBodySendsNullAssignedToId()
    {
        using var db = CreateDbContext();
        db.Tasks.Add(new ProjectTask { Id = TestIds.Of(1), ProjectId = TestIds.Of(1), CreatedById = 1, Summary = "Assigned", Priority = "low", Status = "todo", AssignedToId = 7 });
        await db.SaveChangesAsync();

        // Shaped like the body the task details page sends: the full task, with a nested assignedTo object.
        const string body = """
            {
              "id": "00000001-0000-0000-0000-000000000000", "projectId": "00000001-0000-0000-0000-000000000000", "createdById": 1, "assignedToId": null,
              "assignedTo": { "id": 7, "fullName": "Someone" },
              "priority": "low", "summary": "Assigned", "status": "todo"
            }
            """;
        var requestModel = JsonSerializer.Deserialize<ProjectTask>(body, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

        var controller = new TasksController(db, new TaskService(db), new TestAccessScope())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        var result = await controller.UpdateOne(TestIds.Of(1), requestModel);

        Assert.IsType<OkObjectResult>(result);
        var stored = await db.Tasks.AsNoTracking().SingleAsync(t => t.Id == TestIds.Of(1));
        Assert.Null(stored.AssignedToId);
    }
}
