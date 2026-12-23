using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Reconmap.Api.Application.Services;
using Reconmap.Api.Controllers;
using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;

namespace tests.Controllers;

public class ScanRunsControllerTests
{
    private sealed class StubRecommendations(ToolRecommendationResponse response) : IToolRecommendationService
    {
        public Task<ToolRecommendationResponse> RecommendToolsAsync(ToolRecommendationRequest request) =>
            Task.FromResult(response);
    }

    private static AppDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static ScanRunsController CreateController(AppDbContext db, ToolRecommendationResponse response)
    {
        var controller = new ScanRunsController(db, new StubRecommendations(response))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        controller.HttpContext.Items["DbUser"] = new User { Id = 5 };
        return controller;
    }

    private static ToolRecommendationResponse TwoTools() => new()
    {
        Strategy = "Plan",
        Recommendations =
        [
            new ToolRecommendation { Order = 1, CommandId = "nmap", CommandName = "Nmap", UsageId = "nmap-tcp-syn", ExecutablePath = "nmap", Arguments = "-oX - example.com", Rationale = "ports" },
            new ToolRecommendation { Order = 2, CommandId = "testssl", CommandName = "testssl", UsageId = "testssl-scan", ExecutablePath = "testssl", Arguments = "--jsonfile testssl-output.json example.com", Rationale = "tls" }
        ]
    };

    private static async Task<AppDbContext> DbWithProject()
    {
        var db = CreateDbContext();
        db.Projects.Add(new Project { Id = TestIds.Of(1), Name = "P" });
        await db.SaveChangesAsync();
        return db;
    }

    private static CreateScanRunRequest NewRequest() =>
        new() { ProjectId = TestIds.Of(1), Target = " example.com ", TargetType = "domain", Objective = "Web scan" };

    [Fact]
    public async Task CreateOne_StoresRunTasksAndQueuesJobsWithRealCommandLines()
    {
        using var db = await DbWithProject();
        var controller = CreateController(db, TwoTools());

        var result = await controller.CreateOne(NewRequest());

        Assert.IsType<CreatedResult>(result);
        var run = await db.ScanRuns.Include(r => r.Tasks).SingleAsync();
        Assert.Equal("example.com", run.Target);
        Assert.Equal(5, run.CreatedById);
        Assert.Equal(2, run.Tasks.Count);

        var jobs = await db.Jobs.OrderBy(j => j.ScanRunTaskId).ToListAsync();
        Assert.Equal(2, jobs.Count);
        Assert.All(jobs, j => Assert.Equal(JobStatus.Queued, j.Status));
        Assert.All(jobs, j => Assert.Equal(TestIds.Of(1), j.ProjectId));
        Assert.Equal("nmap -oX - example.com", jobs[0].CommandLine);
        Assert.Equal("nmap-tcp-syn", jobs[0].CommandUsageId);
        Assert.Equal(run.Tasks.Select(t => (int?)t.Id).Order(), jobs.Select(j => j.ScanRunTaskId));
    }

    [Fact]
    public async Task CreateOne_WithNoApplicableTools_ReturnsUnprocessableAndStoresNothing()
    {
        using var db = await DbWithProject();
        var controller = CreateController(db, new ToolRecommendationResponse { Strategy = "No tool fits" });

        var result = await controller.CreateOne(NewRequest());

        Assert.IsType<UnprocessableEntityObjectResult>(result);
        Assert.Empty(db.ScanRuns);
        Assert.Empty(db.Jobs);
    }

    [Fact]
    public async Task CreateOne_RejectsUnknownProject()
    {
        using var db = CreateDbContext();
        var controller = CreateController(db, TwoTools());

        Assert.IsType<BadRequestObjectResult>(await controller.CreateOne(NewRequest()));
    }

    [Fact]
    public async Task GetMany_ReturnsNewestFirstFilteredByProject()
    {
        using var db = await DbWithProject();
        db.Projects.Add(new Project { Id = TestIds.Of(2), Name = "Q" });
        db.ScanRuns.AddRange(
            new ScanRun { ProjectId = TestIds.Of(1), Target = "a", Objective = "o" },
            new ScanRun { ProjectId = TestIds.Of(2), Target = "b", Objective = "o" },
            new ScanRun { ProjectId = TestIds.Of(1), Target = "c", Objective = "o" });
        await db.SaveChangesAsync();
        var controller = CreateController(db, TwoTools());

        var ok = Assert.IsType<OkObjectResult>(await controller.GetMany(TestIds.Of(1)));

        Assert.Equal(["c", "a"], Assert.IsAssignableFrom<IEnumerable<ScanRun>>(ok.Value).Select(r => r.Target));
    }

    [Fact]
    public async Task GetOne_ShowsTheRunnerOfTheLatestJobOfEachTask()
    {
        using var db = await DbWithProject();
        db.Runners.AddRange(new Runner { Id = 1, Name = "old" }, new Runner { Id = 2, Name = "new" });
        var controller = CreateController(db, TwoTools());
        await controller.CreateOne(NewRequest());
        var first = await db.Jobs.OrderBy(j => j.Id).FirstAsync();
        first.RunnerId = 1;
        var retry = new Job { ScanRunTaskId = first.ScanRunTaskId, RetryOfId = first.Id, RunnerId = 2 };
        db.Jobs.Add(retry);
        await db.SaveChangesAsync();

        var ok = Assert.IsType<OkObjectResult>(await controller.GetOne((await db.ScanRuns.SingleAsync()).Id));

        var tasks = Assert.IsType<ScanRun>(ok.Value).Tasks;
        Assert.Equal("new", tasks[0].RunnerName);
        Assert.Equal(retry.Id, tasks[0].JobId);
        Assert.Null(tasks[1].RunnerName);
        Assert.NotNull(tasks[1].JobId);
    }

    [Fact]
    public async Task CreateOne_RefusesAnOutOfScopeTarget()
    {
        using var db = await DbWithProject();
        db.Assets.Add(new Asset { ProjectId = TestIds.Of(1), Name = "example.com", Scope = AssetScope.OutOfScope });
        await db.SaveChangesAsync();

        Assert.IsType<UnprocessableEntityObjectResult>(await CreateController(db, TwoTools()).CreateOne(NewRequest()));
        Assert.Empty(db.ScanRuns);
        Assert.Empty(db.Jobs);
    }

    [Fact]
    public async Task CreateOne_SkipsToolsThatCannotExcludeOutOfScopeAddresses()
    {
        using var db = await DbWithProject();
        db.Assets.Add(new Asset { ProjectId = TestIds.Of(1), Name = "10.0.0.5", Scope = AssetScope.OutOfScope });
        await db.SaveChangesAsync();
        var plan = TwoTools();
        foreach (var tool in plan.Recommendations) tool.Arguments = tool.Arguments!.Replace("example.com", "10.0.0.0/24");
        var request = NewRequest();
        request.Target = "10.0.0.0/24";

        Assert.IsType<CreatedResult>(await CreateController(db, plan).CreateOne(request));

        var run = await db.ScanRuns.Include(r => r.Tasks).SingleAsync();
        Assert.Equal("-oX - 10.0.0.0/24 --exclude 10.0.0.5", Assert.Single(run.Tasks).Arguments);
        Assert.Contains("testssl was skipped", run.Strategy);
        Assert.Equal("nmap -oX - 10.0.0.0/24 --exclude 10.0.0.5", (await db.Jobs.SingleAsync()).CommandLine);
    }
}
