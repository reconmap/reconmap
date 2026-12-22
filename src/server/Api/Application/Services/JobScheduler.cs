namespace Reconmap.Api.Application.Services;

/// <summary>
/// Queues the jobs of recurring schedules when they are due (cron expressions are in UTC), and fails the jobs of
/// runners that stopped responding. Occurrences missed while the API was down are skipped, not run late.
/// </summary>
public sealed class JobScheduler(IServiceScopeFactory scopeFactory, ILogger<JobScheduler> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);

    private readonly HashSet<int> _reportedSchedules = [];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var last = DateTime.UtcNow;
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            var (after, until) = (last, DateTime.UtcNow);
            last = until;
            try
            {
                await RunOnceAsync(after, until, stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Unable to queue scheduled jobs or check job leases");
            }
        }
    }

    private async Task RunOnceAsync(DateTime after, DateTime until, CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var jobService = scope.ServiceProvider.GetRequiredService<JobService>();

        var lost = await jobService.FailExpiredAsync(cancellationToken);
        if (lost > 0) logger.LogWarning("{JobCount} jobs failed because their runner stopped responding", lost);

        foreach (var schedule in await jobService.EnqueueDueAsync(after, until, cancellationToken))
            if (_reportedSchedules.Add(schedule.Id))
                logger.LogWarning("Command schedule {ScheduleId} never runs: '{CronExpression}' is not a valid cron expression",
                    schedule.Id, schedule.CronExpression);
    }
}
