using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Reconmap.Api.Application.Services;
using Reconmap.Api.Controllers;
using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;
using Reconmap.Api.Infrastructure.Security;

namespace tests.Controllers;

public class JobsControllerTests
{
    private readonly AppDbContext _db = new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    public JobsControllerTests()
    {
        _db.Runners.Add(new Runner { Id = 1, Name = "A", ClientId = "client-a" });
        _db.Jobs.Add(new Job { Id = 10, ProjectId = TestIds.Of(1), CommandLine = "echo hi" });
        _db.SaveChanges();
    }

    private JobsController CreateController(string username, string azp, IRequestAccessScope? scope = null) =>
        new(_db, new JobService(_db, new RecordingQueue()), scope ?? new TestAccessScope(isPrivileged: true))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim("preferred_username", username), new Claim("azp", azp)], "test"))
                }
            }
        };

    [Fact]
    public async Task ARunnerClaimsRenewsAndFinishesAJob()
    {
        var runner = CreateController("service-account-client-a", "client-a");

        var ok = Assert.IsType<OkObjectResult>(await runner.Claim());
        var job = Assert.IsType<ClaimedJob>(ok.Value);
        Assert.Equal((10, "echo hi", 300), (job.Id, job.CommandLine, job.LeaseSeconds));
        Assert.IsType<NoContentResult>(await runner.Claim());

        Assert.IsType<NoContentResult>(await runner.RenewLease(10));
        Assert.IsType<BadRequestObjectResult>(await runner.ReportResult(10, new JobResultRequest { Status = "running" }));
        Assert.IsType<NoContentResult>(await runner.ReportResult(10, new JobResultRequest { Status = "succeeded" }));
        Assert.IsType<ConflictResult>(await runner.RenewLease(10));
    }

    [Theory]
    [InlineData("alice", "client-a")] // a person, whatever the client
    [InlineData("service-account-other", "other")] // a machine client that is not a registered runner
    public async Task OnlyRegisteredRunnersCanClaim(string username, string azp)
    {
        var controller = CreateController(username, azp);

        Assert.IsType<ForbidResult>(await controller.Claim());
        Assert.IsType<ForbidResult>(await controller.RenewLease(10));
        Assert.IsType<ForbidResult>(await controller.ReportResult(10, new JobResultRequest { Status = "failed" }));
        Assert.Equal(JobStatus.Queued, (await _db.Jobs.SingleAsync()).Status);
    }

    [Fact]
    public async Task PeopleOnlySeeAndChangeJobsOfTheirProjects()
    {
        var outsider = CreateController("bob", "dashboard", new TestAccessScope(2, false, TestIds.Of(2)));
        Assert.Empty(Assert.IsType<List<JobView>>(Assert.IsType<OkObjectResult>(await outsider.GetMany(null, null)).Value));
        Assert.IsType<NotFoundResult>(await outsider.Cancel(10));
        Assert.IsType<NotFoundResult>(await outsider.Retry(10));

        var member = CreateController("alice", "dashboard", new TestAccessScope(3, false, TestIds.Of(1)));
        Assert.Single(Assert.IsType<List<JobView>>(Assert.IsType<OkObjectResult>(await member.GetMany(null, null)).Value));
        Assert.IsType<ConflictObjectResult>(await member.Retry(10));
        Assert.IsType<NoContentResult>(await member.Cancel(10));
    }
}
