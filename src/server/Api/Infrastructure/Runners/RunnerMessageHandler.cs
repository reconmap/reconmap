using Microsoft.EntityFrameworkCore;
using Reconmap.Api.Application.Services;
using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;
using Reconmap.Api.Infrastructure.Runners.Protocol;
using Job = Reconmap.Api.Infrastructure.Runners.Protocol.Job;

namespace Reconmap.Api.Infrastructure.Runners;

/// <summary>Carries out the requests runners send through their channel.</summary>
public sealed class RunnerMessageHandler(AppDbContext dbContext, JobService jobService)
{
    /// <summary>Returns the reply, or null when the runner was deleted and must be disconnected.</summary>
    public async Task<ServerMessage?> HandleAsync(int runnerId, RunnerMessage request)
    {
        var runner = await dbContext.Runners.FirstOrDefaultAsync(r => r.Id == runnerId);
        if (runner == null) return null;

        var reply = request.PayloadCase switch
        {
            RunnerMessage.PayloadOneofCase.Boot => await BootAsync(runner, request.Boot),
            RunnerMessage.PayloadOneofCase.Ping => await PingAsync(runner),
            RunnerMessage.PayloadOneofCase.ClaimJob => await ClaimJobAsync(runner),
            RunnerMessage.PayloadOneofCase.RenewLease =>
                AckOrLost(await jobService.RenewAsync(request.RenewLease.JobId, runner.Id)),
            RunnerMessage.PayloadOneofCase.JobResult => await FinishJobAsync(runner, request.JobResult),
            _ => Failure("This API does not understand the request. Upgrade it to the version of the runner.")
        };
        reply.RequestId = request.RequestId;
        return reply;
    }

    public static ServerMessage Failure(string message) => new() { Error = new Error { Message = message } };

    private async Task<ServerMessage> BootAsync(Runner runner, Boot boot)
    {
        runner.LastBootAt = DateTime.UtcNow;
        runner.Version = NullIfEmpty(boot.Version);
        runner.Hostname = NullIfEmpty(boot.Hostname);
        runner.Arch = NullIfEmpty(boot.Arch);
        runner.Cpu = NullIfEmpty(boot.Cpu);
        runner.Memory = NullIfEmpty(boot.Memory);
        runner.Os = NullIfEmpty(boot.Os);
        runner.Ip = NullIfEmpty(boot.Ip);
        runner.ListenAddr = NullIfEmpty(boot.ListenAddr);
        return await PingAsync(runner);
    }

    private async Task<ServerMessage> PingAsync(Runner runner)
    {
        runner.LastPingAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync();
        return new ServerMessage { Ack = new Ack() };
    }

    private async Task<ServerMessage> ClaimJobAsync(Runner runner)
    {
        var job = await jobService.ClaimAsync(runner.Id);
        if (job == null) return new ServerMessage { NoJob = new NoJob() };

        return new ServerMessage
        {
            Job = new Job
            {
                Id = job.Id,
                CommandLine = job.CommandLine ?? string.Empty,
                CommandUsageId = job.CommandUsageId ?? string.Empty,
                ProjectId = job.ProjectId?.ToString() ?? string.Empty,
                RepositoryId = job.RepositoryId?.ToString() ?? string.Empty,
                ScanRunTaskId = job.ScanRunTaskId ?? 0,
                LeaseSeconds = (int)JobService.LeaseDuration.TotalSeconds
            }
        };
    }

    private async Task<ServerMessage> FinishJobAsync(Runner runner, JobResult result)
    {
        if (result.Status is not (JobResult.Types.Status.Succeeded or JobResult.Types.Status.Failed))
            return Failure("Invalid job status.");

        return AckOrLost(await jobService.FinishAsync(result.JobId, runner.Id,
            result.Status == JobResult.Types.Status.Succeeded, NullIfEmpty(result.Error), NullIfEmpty(result.CommitSha)));
    }

    private static ServerMessage AckOrLost(bool held) =>
        held ? new ServerMessage { Ack = new Ack() } : new ServerMessage { JobLost = new JobLost() };

    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;
}
