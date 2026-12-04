using Reconmap.Api.Application.Services;
using Reconmap.Api.Common.Messaging;
using Reconmap.Api.Controllers;
using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace tests.Controllers;

public class FindingsControllerUpdateTests
{
    private static readonly Guid ProjectA = TestIds.Of(1);
    private static readonly Guid ProjectB = TestIds.Of(2);
    private static readonly Guid FindingId = TestIds.Of(20);

    private sealed class NullMessageQueue : IMessageQueue
    {
        public Task PublishAsync<T>(string queueName, T message) => Task.CompletedTask;

        public Task SubscribeAsync<T>(string queueName, Func<T, Task> handler, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    private static async Task<AppDbContext> CreateDbWithFindingAsync()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AppDbContext(options);
        db.Findings.Add(new Finding { Id = FindingId, ProjectId = ProjectA, CreatedById = 1, Summary = "Original", Risk = "low" });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return db;
    }

    private static FindingsController CreateController(AppDbContext db, TestAccessScope scope) =>
        new(db, new NullMessageQueue(), scope, new FindingService(db))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

    private static Finding Body(Guid? projectId, int? createdById = 1, bool isTemplate = false) => new()
    {
        Id = FindingId, ProjectId = projectId, CreatedById = createdById, IsTemplate = isTemplate,
        Summary = "Edited", Risk = "low"
    };

    [Fact]
    public async Task UpdateOne_ForbidsMovingFindingToProjectTheCallerCannotAccess()
    {
        using var db = await CreateDbWithFindingAsync();
        var controller = CreateController(db, new TestAccessScope(1, false, ProjectA));

        var result = await controller.UpdateOne(FindingId, Body(ProjectB));

        Assert.IsType<ForbidResult>(result);
        var stored = await db.Findings.AsNoTracking().SingleAsync(f => f.Id == FindingId);
        Assert.Equal(ProjectA, stored.ProjectId);
        Assert.Equal("Original", stored.Summary);
    }

    [Fact]
    public async Task UpdateOne_ForbidsDetachingFindingFromItsProjectForNonPrivilegedUsers()
    {
        using var db = await CreateDbWithFindingAsync();
        var controller = CreateController(db, new TestAccessScope(1, false, ProjectA));

        var result = await controller.UpdateOne(FindingId, Body(null));

        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task UpdateOne_AllowsMovingFindingToAnAccessibleProject()
    {
        using var db = await CreateDbWithFindingAsync();
        var controller = CreateController(db, new TestAccessScope(1, false, ProjectA, ProjectB));

        var result = await controller.UpdateOne(FindingId, Body(ProjectB));

        Assert.IsType<OkObjectResult>(result);
        var stored = await db.Findings.AsNoTracking().SingleAsync(f => f.Id == FindingId);
        Assert.Equal(ProjectB, stored.ProjectId);
    }

    [Fact]
    public async Task UpdateOne_AcceptsUnchangedProjectWithoutCheckingAccess()
    {
        using var db = await CreateDbWithFindingAsync();
        var controller = CreateController(db, new TestAccessScope(1, false));

        var result = await controller.UpdateOne(FindingId, Body(ProjectA));

        Assert.IsType<OkObjectResult>(result);
        var stored = await db.Findings.AsNoTracking().SingleAsync(f => f.Id == FindingId);
        Assert.Equal("Edited", stored.Summary);
    }

    [Fact]
    public async Task UpdateOne_IgnoresCreatedByIdAndIsTemplate()
    {
        using var db = await CreateDbWithFindingAsync();
        var controller = CreateController(db, new TestAccessScope(1, false, ProjectA));

        var result = await controller.UpdateOne(FindingId, Body(ProjectA, createdById: 99, isTemplate: true));

        Assert.IsType<OkObjectResult>(result);
        var stored = await db.Findings.AsNoTracking().SingleAsync(f => f.Id == FindingId);
        Assert.Equal(1, stored.CreatedById);
        Assert.False(stored.IsTemplate);
        Assert.Equal("Edited", stored.Summary);
    }
}
