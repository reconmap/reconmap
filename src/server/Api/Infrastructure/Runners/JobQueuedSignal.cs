using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Reconmap.Api.Domain.Entities;
using StackExchange.Redis;

namespace Reconmap.Api.Infrastructure.Runners;

/// <summary>
/// Tells every API process that a job was queued, so that the runners connected to it can claim it at once.
/// Signals can get lost: runners also ask for jobs periodically.
/// </summary>
public interface IJobQueuedSignal
{
    Task PublishAsync();

    /// <summary>Calls the handler on each signal, until the result is disposed.</summary>
    Task<IAsyncDisposable> SubscribeAsync(Action handler);
}

/// <summary>Uses Redis, because jobs are also queued by the MCP server and by other API instances.</summary>
public sealed class RedisJobQueuedSignal(IConnectionMultiplexer redis, ILogger<RedisJobQueuedSignal> logger) : IJobQueuedSignal
{
    private static readonly RedisChannel Channel = RedisChannel.Literal("reconmap:jobs:queued");

    public async Task PublishAsync()
    {
        try
        {
            await redis.GetSubscriber().PublishAsync(Channel, RedisValue.EmptyString, CommandFlags.FireAndForget);
        }
        catch (RedisException exception)
        {
            logger.LogWarning(exception, "Unable to tell runners that a job was queued; they will find it on their next poll");
        }
    }

    public async Task<IAsyncDisposable> SubscribeAsync(Action handler)
    {
        var subscription = new Subscription(redis.GetSubscriber(), (_, _) => handler(), logger);
        await subscription.StartAsync();
        return subscription;
    }

    private sealed class Subscription(ISubscriber subscriber, Action<RedisChannel, RedisValue> handler, ILogger logger)
        : IAsyncDisposable
    {
        public async Task StartAsync()
        {
            try
            {
                await subscriber.SubscribeAsync(Channel, handler);
            }
            catch (Exception exception) when (exception is RedisException or TimeoutException)
            {
                logger.LogWarning(exception, "Unable to listen for queued jobs; the runner will find them on its next poll");
            }
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                await subscriber.UnsubscribeAsync(Channel, handler);
            }
            catch (Exception exception) when (exception is RedisException or TimeoutException)
            {
                logger.LogDebug(exception, "Unable to stop listening for queued jobs");
            }
        }
    }
}

/// <summary>Sends the signal when queued jobs are saved, whichever part of the application queued them.</summary>
/// <remarks>Scoped, like the database context it belongs to.</remarks>
public sealed class JobQueuedInterceptor(IJobQueuedSignal signal) : SaveChangesInterceptor
{
    private bool _queuesJobs;

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        _queuesJobs = QueuesJobs(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        _queuesJobs = QueuesJobs(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        if (_queuesJobs) _ = signal.PublishAsync();
        return result;
    }

    public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
        CancellationToken cancellationToken = default)
    {
        if (_queuesJobs) await signal.PublishAsync();
        return result;
    }

    private static bool QueuesJobs(DbContext? context) =>
        context != null && context.ChangeTracker.Entries<Job>()
            .Any(entry => entry is { State: EntityState.Added, Entity.Status: JobStatus.Queued });
}
