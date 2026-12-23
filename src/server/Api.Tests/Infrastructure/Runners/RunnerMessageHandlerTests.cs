using Microsoft.EntityFrameworkCore;
using Reconmap.Api.Application.Services;
using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;
using Reconmap.Api.Infrastructure.Runners;
using Reconmap.Api.Infrastructure.Runners.Protocol;
using Job = Reconmap.Api.Domain.Entities.Job;
using Reply = Reconmap.Api.Infrastructure.Runners.Protocol.ServerMessage.PayloadOneofCase;

namespace tests.Infrastructure.Runners;

public class RunnerMessageHandlerTests
{
    private readonly AppDbContext _db = new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly RunnerMessageHandler _handler;

    public RunnerMessageHandlerTests()
    {
        _db.Runners.AddRange(new Runner { Id = 1, Name = "A" }, new Runner { Id = 2, Name = "B" });
        _db.Jobs.Add(new Job { Id = 10, ProjectId = TestIds.Of(1), CommandLine = "echo hi" });
        _db.SaveChanges();
        _handler = new RunnerMessageHandler(_db, new JobService(_db, new RecordingQueue()));
    }

    private async Task<ServerMessage> Send(RunnerMessage message, int runnerId = 1)
    {
        message.RequestId = 77;
        var reply = await _handler.HandleAsync(runnerId, message);
        Assert.NotNull(reply);
        Assert.Equal(77ul, reply.RequestId);
        return reply;
    }

    private static RunnerMessage Claim() => new() { ClaimJob = new ClaimJob() };
    private static RunnerMessage Renew(int jobId) => new() { RenewLease = new RenewLease { JobId = jobId } };

    private static RunnerMessage Result(JobResult.Types.Status status, string error = "") =>
        new() { JobResult = new JobResult { JobId = 10, Status = status, Error = error } };

    [Fact]
    public async Task ARunnerClaimsRenewsAndFinishesAJob()
    {
        var job = (await Send(Claim())).Job;
        Assert.Equal((10, "echo hi", 300), (job.Id, job.CommandLine, job.LeaseSeconds));
        Assert.Equal((TestIds.Of(1).ToString(), "", 0), (job.ProjectId, job.RepositoryId, job.ScanRunTaskId));
        Assert.Equal(Reply.NoJob, (await Send(Claim())).PayloadCase);

        Assert.Equal(Reply.Ack, (await Send(Renew(10))).PayloadCase);
        Assert.Equal(Reply.Error, (await Send(Result(JobResult.Types.Status.Unspecified))).PayloadCase);
        Assert.Equal(Reply.Ack, (await Send(Result(JobResult.Types.Status.Failed, "boom"))).PayloadCase);
        Assert.Equal(Reply.JobLost, (await Send(Renew(10))).PayloadCase);

        var saved = await _db.Jobs.SingleAsync();
        Assert.Equal((JobStatus.Failed, "boom", 1), (saved.Status, saved.Error, saved.RunnerId));
    }

    [Fact]
    public async Task ARunnerCannotTouchTheJobOfAnother()
    {
        await Send(Claim());

        Assert.Equal(Reply.JobLost, (await Send(Renew(10), runnerId: 2)).PayloadCase);
        Assert.Equal(Reply.JobLost, (await Send(Result(JobResult.Types.Status.Succeeded), runnerId: 2)).PayloadCase);
        Assert.Equal(JobStatus.Running, (await _db.Jobs.SingleAsync()).Status);
    }

    [Fact]
    public async Task BootRecordsTheRunnerDetailsAndPingOnlyTheTime()
    {
        var boot = new Boot
        {
            Version = "1.0.0", Hostname = "test-host", Arch = "amd64", Cpu = "4 cores", Memory = "8GB", Os = "linux",
            Ip = "127.0.0.1", ListenAddr = ":10000"
        };
        Assert.Equal(Reply.Ack, (await Send(new RunnerMessage { Boot = boot })).PayloadCase);
        Assert.Equal(Reply.Ack, (await Send(new RunnerMessage { Ping = new Ping() }, runnerId: 2)).PayloadCase);

        var booted = await _db.Runners.SingleAsync(r => r.Id == 1);
        Assert.NotNull(booted.LastBootAt);
        Assert.NotNull(booted.LastPingAt);
        Assert.Equal(("1.0.0", "test-host", "4 cores", ":10000"), (booted.Version, booted.Hostname, booted.Cpu, booted.ListenAddr));
        var pinged = await _db.Runners.SingleAsync(r => r.Id == 2);
        Assert.Null(pinged.LastBootAt);
        Assert.NotNull(pinged.LastPingAt);
    }

    [Fact]
    public async Task UnknownRequestsFailAndDeletedRunnersGetNoReply()
    {
        Assert.Equal(Reply.Error, (await Send(new RunnerMessage())).PayloadCase);
        Assert.Null(await _handler.HandleAsync(99, Claim()));
        Assert.Equal(JobStatus.Queued, (await _db.Jobs.SingleAsync()).Status);
    }
}
