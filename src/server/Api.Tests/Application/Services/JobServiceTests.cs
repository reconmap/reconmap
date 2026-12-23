using Microsoft.EntityFrameworkCore;
using Reconmap.Api.Application.Services;
using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;

namespace tests.Application.Services;

public class JobServiceTests
{
    private const int RunnerA = 1;
    private const int RunnerB = 2;

    private readonly DbContextOptions<AppDbContext> _options =
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;

    private readonly RecordingQueue _queue = new();
    private readonly AppDbContext _db;
    private readonly JobService _jobs;

    public JobServiceTests()
    {
        _db = new AppDbContext(_options);
        _db.Projects.Add(new Project { Id = TestIds.Of(1), Name = "P" });
        _db.Runners.AddRange(new Runner { Id = RunnerA, Name = "A" }, new Runner { Id = RunnerB, Name = "B" });
        _db.SaveChanges();
        _jobs = new JobService(_db, _queue);
    }

    private async Task<Job> AddJob(string status = JobStatus.Queued, Guid? projectId = null)
    {
        var job = new Job { Status = status, ProjectId = projectId ?? TestIds.Of(1), CommandLine = "echo hi" };
        _db.Jobs.Add(job);
        await _db.SaveChangesAsync();
        return job;
    }

    private async Task<ScanRun> AddRunWithJobs(int tasks = 2, Guid? repositoryId = null)
    {
        var run = new ScanRun { ProjectId = TestIds.Of(1), Target = "example.com", RepositoryId = repositoryId };
        for (var i = 0; i < tasks; i++) run.Tasks.Add(new ScanRunTask { Position = i, CommandId = "nmap" });
        _db.ScanRuns.Add(run);
        await _db.SaveChangesAsync();
        _db.Jobs.AddRange(run.Tasks.Select(t => new Job { ProjectId = run.ProjectId, ScanRunTaskId = t.Id }));
        await _db.SaveChangesAsync();
        return run;
    }

    private async Task ExpireLease(Job job)
    {
        job.LeaseExpiresAt = DateTime.UtcNow.AddSeconds(-1);
        await _db.SaveChangesAsync();
    }

    [Fact]
    public async Task Claim_HandsOutEachJobOnceOldestFirst()
    {
        var first = await AddJob();
        var second = await AddJob();

        Assert.Equal(first.Id, (await _jobs.ClaimAsync(RunnerA))!.Id);
        Assert.Equal(second.Id, (await _jobs.ClaimAsync(RunnerB))!.Id);
        Assert.Null(await _jobs.ClaimAsync(RunnerA));

        Assert.Equal(RunnerA, first.RunnerId);
        Assert.Equal(JobStatus.Running, first.Status);
        Assert.NotNull(first.StartedAt);
        Assert.True(first.LeaseExpiresAt > DateTime.UtcNow);
    }

    [Fact]
    public async Task OnlyTheHolderCanRenewAndFinish()
    {
        var job = await AddJob();
        await _jobs.ClaimAsync(RunnerA);

        Assert.False(await _jobs.RenewAsync(job.Id, RunnerB));
        Assert.False(await _jobs.FinishAsync(job.Id, RunnerB, true, null, null));

        Assert.True(await _jobs.RenewAsync(job.Id, RunnerA));
        Assert.True(await _jobs.FinishAsync(job.Id, RunnerA, true, null, null));
        Assert.Equal(JobStatus.Succeeded, job.Status);
        Assert.NotNull(job.FinishedAt);
        Assert.False(await _jobs.RenewAsync(job.Id, RunnerA));
    }

    [Fact]
    public async Task FailExpired_FailsLostJobsAndDoesNotRunThemAgain()
    {
        var run = await AddRunWithJobs(tasks: 1);
        var job = (await _jobs.ClaimAsync(RunnerA))!;
        Assert.Equal(0, await _jobs.FailExpiredAsync());
        await ExpireLease(job);

        Assert.Equal(1, await _jobs.FailExpiredAsync());

        Assert.Equal(JobStatus.Failed, job.Status);
        Assert.Equal(JobService.LostRunnerError, job.Error);
        Assert.Equal(ScanStatus.Failed, run.Status);
        Assert.Equal(JobService.LostRunnerError, run.Tasks[0].Error);
        Assert.False(await _jobs.RenewAsync(job.Id, RunnerA));
        Assert.Null(await _jobs.ClaimAsync(RunnerB));
    }

    [Fact]
    public async Task JobsDriveTheStatusOfTheirScan()
    {
        var run = await AddRunWithJobs();

        var first = (await _jobs.ClaimAsync(RunnerA))!;
        Assert.Equal(ScanStatus.Running, run.Status);
        await _jobs.FinishAsync(first.Id, RunnerA, true, null, null);
        Assert.Equal(ScanStatus.Running, run.Status);
        var second = (await _jobs.ClaimAsync(RunnerA))!;
        await _jobs.FinishAsync(second.Id, RunnerA, false, "exec: not found", null);

        Assert.Equal(ScanStatus.Partial, run.Status);
        Assert.Equal("exec: not found", run.Tasks[1].Error);
        Assert.NotNull(run.Tasks[1].FinishedAt);
    }

    [Fact]
    public async Task ScanFinishes_WhenItsLastToolsFinishAtTheSameTime()
    {
        var run = await AddRunWithJobs();
        await _jobs.ClaimAsync(RunnerA);
        var second = (await _jobs.ClaimAsync(RunnerB))!;

        // Another request finishes the first tool while this one still remembers it as running.
        await using (var otherDb = new AppDbContext(_options))
        {
            var first = await otherDb.Jobs.OrderBy(j => j.Id).FirstAsync();
            await new JobService(otherDb, _queue).FinishAsync(first.Id, RunnerA, false, "boom", null);
        }
        await _jobs.FinishAsync(second.Id, RunnerB, false, "boom", null);

        Assert.Equal(ScanStatus.Failed, run.Status);
        Assert.Equal(ScanStatus.Skipped, run.AggregateStatus);
        Assert.Equal(ScanStatus.Skipped, run.ReportStatus);
        Assert.Empty(_queue.Published);
    }

    [Theory]
    [InlineData("ABCDEF1234567", "abcdef1234567")]
    [InlineData("<script>", null)]
    public async Task Finish_RecordsValidCommitsOnTaskAndRepository(string reported, string? expected)
    {
        _db.ProjectRepositories.Add(new ProjectRepository { Id = TestIds.Of(9), ProjectId = TestIds.Of(1), Name = "app", Url = "https://github.com/a/app.git" });
        var run = await AddRunWithJobs(tasks: 1, repositoryId: TestIds.Of(9));
        var job = (await _jobs.ClaimAsync(RunnerA))!;

        await _jobs.FinishAsync(job.Id, RunnerA, true, null, reported);

        Assert.Equal(expected, run.Tasks[0].CommitSha);
        Assert.Equal(expected, (await _db.ProjectRepositories.SingleAsync()).LastScannedCommit);
    }

    [Fact]
    public async Task Retry_QueuesANewJobOnceAndReopensTheScan()
    {
        var run = await AddRunWithJobs(tasks: 1);
        var job = (await _jobs.ClaimAsync(RunnerA))!;
        Assert.NotNull(await _jobs.RetryAsync(job));
        await _jobs.FinishAsync(job.Id, RunnerA, false, "boom", null);
        Assert.Equal(ScanStatus.Skipped, run.ReportStatus);

        Assert.Null(await _jobs.RetryAsync(job));

        Assert.Equal(JobStatus.Failed, job.Status);
        Assert.Equal(ScanStatus.Queued, run.Status);
        Assert.Null(run.Tasks[0].Error);
        Assert.Equal(ScanStatus.Pending, run.Tasks[0].ParseStatus);
        Assert.Equal(ScanStatus.Pending, run.AggregateStatus);
        Assert.Equal(ScanStatus.Pending, run.ReportStatus);
        Assert.NotNull(await _jobs.RetryAsync(job));

        var retry = (await _jobs.ClaimAsync(RunnerB))!;
        Assert.Equal(job.Id, retry.RetryOfId);
        Assert.Equal(job.ScanRunTaskId, retry.ScanRunTaskId);
    }

    [Fact]
    public async Task Retry_WaitsForTheReportBeingGenerated()
    {
        var run = await AddRunWithJobs(tasks: 1);
        var job = (await _jobs.ClaimAsync(RunnerA))!;
        await _jobs.FinishAsync(job.Id, RunnerA, false, "boom", null);
        run.ReportStatus = ScanStatus.Running;
        await _db.SaveChangesAsync();

        Assert.NotNull(await _jobs.RetryAsync(job));
        Assert.Single(_db.Jobs);
    }

    [Fact]
    public async Task Cancel_OnlyAffectsQueuedJobs()
    {
        var run = await AddRunWithJobs();
        var running = (await _jobs.ClaimAsync(RunnerA))!;
        var queued = await _db.Jobs.SingleAsync(j => j.Status == JobStatus.Queued);

        Assert.False(await _jobs.CancelAsync(running));
        Assert.True(await _jobs.CancelAsync(queued));

        Assert.Equal(JobStatus.Cancelled, queued.Status);
        Assert.Equal(ScanStatus.Failed, run.Tasks[1].Status);
        Assert.Null(await _jobs.ClaimAsync(RunnerA));
    }

    private static readonly DateTime Noon = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private async Task<CommandSchedule> AddSchedule(string cron)
    {
        var schedule = new CommandSchedule { CronExpression = cron, ArgumentValues = "echo hi", ProjectId = TestIds.Of(1) };
        _db.CommandSchedules.Add(schedule);
        await _db.SaveChangesAsync();
        return schedule;
    }

    [Fact]
    public async Task EnqueueDue_QueuesOneJobPerOccurrence()
    {
        var schedule = await AddSchedule("0 12 * * *");

        await _jobs.EnqueueDueAsync(Noon.AddSeconds(-20), Noon.AddSeconds(-10));
        Assert.Empty(_db.Jobs);

        await _jobs.EnqueueDueAsync(Noon.AddSeconds(-10), Noon);
        await _jobs.EnqueueDueAsync(Noon, Noon.AddSeconds(10));

        var job = await _db.Jobs.SingleAsync();
        Assert.Equal(schedule.Id, job.CommandScheduleId);
        Assert.Equal(Noon, job.ScheduledFor);
        Assert.Equal("echo hi", job.CommandLine);
    }

    [Fact]
    public async Task EnqueueDue_SkipsSchedulesWhosePreviousJobIsUnfinished()
    {
        await AddSchedule("* * * * *");
        await _jobs.EnqueueDueAsync(Noon.AddSeconds(-10), Noon);
        await _jobs.EnqueueDueAsync(Noon, Noon.AddMinutes(1));
        var job = await _db.Jobs.SingleAsync();

        await _jobs.ClaimAsync(RunnerA);
        await _jobs.FinishAsync(job.Id, RunnerA, true, null, null);
        await _jobs.EnqueueDueAsync(Noon.AddMinutes(1), Noon.AddMinutes(2));

        Assert.Equal(2, await _db.Jobs.CountAsync());
    }

    [Fact]
    public async Task EnqueueDue_ConvertsOneOffSchedulesAndReportsInvalidOnes()
    {
        await AddSchedule("once");
        var invalid = await AddSchedule("not cron");

        var reported = await _jobs.EnqueueDueAsync(Noon, Noon.AddSeconds(10));

        Assert.Equal(invalid.Id, Assert.Single(reported).Id);
        Assert.Single(_db.Jobs);
        Assert.Single(_db.CommandSchedules);
    }

    [Fact]
    public async Task List_PutsUnfinishedJobsFirstAndRespectsProjectAccess()
    {
        var running = await AddJob();
        await _jobs.ClaimAsync(RunnerA);
        var failed = await AddJob(JobStatus.Failed);
        var otherProject = await AddJob(JobStatus.Succeeded, TestIds.Of(2));
        var queued = await AddJob();

        var all = await _jobs.ListAsync(null, null, null, 20);
        Assert.Equal([running.Id, queued.Id, otherProject.Id, failed.Id], all.Select(j => j.Id));
        Assert.Equal("A", all[0].RunnerName);
        Assert.Equal("P", all[0].ProjectName);
        Assert.Equal([false, false, false, true], all.Select(j => j.CanRetry));

        Assert.DoesNotContain(await _jobs.ListAsync(null, null, [TestIds.Of(1)], 20), j => j.Id == otherProject.Id);
        Assert.Equal(running.Id, Assert.Single(await _jobs.ListAsync(RunnerA, null, null, 20)).Id);
        Assert.Equal(queued.Id, Assert.Single(await _jobs.ListAsync(null, JobStatus.Queued, null, 20)).Id);
    }

    [Fact]
    public async Task Claim_FailsJobsOnOutOfScopeAssetsAndHandsOutTheNext()
    {
        var run = await AddRunWithJobs(tasks: 1);
        var blocked = await _db.Jobs.SingleAsync();
        blocked.CommandLine = "nmap -oX - example.com";
        _db.Assets.Add(new Asset { ProjectId = TestIds.Of(1), Name = "example.com", Scope = AssetScope.OutOfScope });
        var next = await AddJob();

        Assert.Equal(next.Id, (await _jobs.ClaimAsync(RunnerA))!.Id);

        Assert.Equal(JobStatus.Failed, blocked.Status);
        Assert.Contains("out of scope", blocked.Error);
        Assert.Null(blocked.RunnerId);
        Assert.Equal(ScanStatus.Failed, run.Status);

        // Once the asset is back in scope, the job can be retried.
        (await _db.Assets.SingleAsync()).Scope = AssetScope.InScope;
        await _db.SaveChangesAsync();
        Assert.Null(await _jobs.RetryAsync(blocked));
        Assert.Equal("nmap -oX - example.com", (await _jobs.ClaimAsync(RunnerA))!.CommandLine);
    }

    [Fact]
    public async Task Claim_ExcludesAssetsTakenOutOfScopeAfterTheScanWasQueued()
    {
        var run = await AddRunWithJobs(tasks: 1);
        run.Tasks[0].ExecutablePath = "nmap";
        var job = await _db.Jobs.SingleAsync();
        job.CommandId = "nmap";
        job.CommandLine = "nmap 10.0.0.0/24";
        _db.Assets.Add(new Asset { ProjectId = TestIds.Of(1), Name = "10.0.0.5", Scope = AssetScope.OutOfScope });
        await _db.SaveChangesAsync();

        Assert.Equal("nmap 10.0.0.0/24 --exclude 10.0.0.5", (await _jobs.ClaimAsync(RunnerA))!.CommandLine);
        Assert.Equal("10.0.0.0/24 --exclude 10.0.0.5", run.Tasks[0].Arguments);
    }
}
