using System.Text.Json;
using Reconmap.Api.Application.CommandParsers;
using Reconmap.Api.Application.Commands;
using Reconmap.Api.Common;
using Reconmap.Api.Common.Messaging;
using Reconmap.Api.Controllers;
using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Reconmap.Api.Application.Services;

public class CommandResultProcessor(
    ILogger<CommandResultProcessor> logger,
    IServiceScopeFactory _scopeFactory,
    IMessageQueue messageQueue) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await messageQueue.SubscribeAsync<CommandProcessorJob>("tasks", async job =>
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            logger.LogInformation("Task queue popped");

            if (job.ScanRunTaskId is not int scanRunTaskId)
            {
                try
                {
                    await ProcessAsync(scope.ServiceProvider, db, job, stoppingToken);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed to process the output of command usage '{UsageId}'", job.CommandUsageId);
                }
                return;
            }

            // Output from a scan run: track the parse so the run can move on to aggregating and reporting.
            await ScanRunPipeline.SetParseStatusAsync(db, messageQueue, scanRunTaskId, ScanStatus.Running,
                cancellationToken: stoppingToken);
            try
            {
                var (numAssets, numFindings) = await ProcessAsync(scope.ServiceProvider, db, job, stoppingToken);
                db.ChangeTracker.Clear();
                await ScanRunPipeline.SetParseStatusAsync(db, messageQueue, scanRunTaskId, ScanStatus.Succeeded,
                    numAssets, numFindings, cancellationToken: stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to parse the output of scan task {TaskId}", scanRunTaskId);
                db.ChangeTracker.Clear();
                await ScanRunPipeline.SetParseStatusAsync(db, messageQueue, scanRunTaskId, ScanStatus.Failed,
                    error: ex.Message, cancellationToken: stoppingToken);
            }
        }, stoppingToken);
    }

    /// <summary>Parses a command output into assets and findings, and returns how many new ones it added.</summary>
    private async Task<(int Assets, int Findings)> ProcessAsync(IServiceProvider services, AppDbContext db,
        CommandProcessorJob job, CancellationToken stoppingToken)
    {
        var aiService = services.GetRequiredService<IAiService>();
        var assetUpsert = services.GetRequiredService<IAssetUpsertService>();

        var commandUsage = CommandDiscovery.FindUsageById(job.CommandUsageId)
            ?? throw new InvalidOperationException($"Command usage with ID '{job.CommandUsageId}' not found.");
        var parser = CommandParserDiscovery.Create(services, commandUsage.OutputParser);
        var result = parser.Parse(job);
        var numHosts = 0;
        if (result.assets.Count > 0)
        {
            try
            {
                numHosts = await assetUpsert.UpsertTreeAsync(job.ProjectId, null, result.assets,
                    commandUsage.OutputParser, stoppingToken);
            }
            catch (Exception dbUpdateException)
            {
                logger.LogError(dbUpdateException, "An error occurred while processing command results");
                db.ChangeTracker.Clear();
            }
        }

        if (numHosts > 0)
        {
            // Jobs without a user (e.g. runner uploads) have nobody to notify
            if (job.UserId is int toUserId)
            {
                var notification = new Notification
                {
                    ToUserId = toUserId,
                    Title = "New assets found",
                    Content =
                        $"A total of '{numHosts}' new assets have been found by the '{commandUsage.OutputParser}' command",
                    Status = "unread"
                };
                db.Notifications.Add(notification);
                await db.SaveChangesAsync(stoppingToken);
            }
        }

        var numFindingsAdded = 0;
        var numFindings = result.findings.Count;
        if (numFindings > 0)
        {
            var duplicates = new FindingDuplicates(db);
            foreach (var finding in result.findings)
            {
                finding.ProjectId = job.ProjectId;
                finding.Risk ??= "medium";
                finding.Risk = "medium"; // @todo convert non-conventional risks

                finding.CreatedById = job.UserId;
                if (finding.Asset != null)
                {
                    finding.AssetId = (await assetUpsert.UpsertAsync(job.ProjectId, null, finding.Asset,
                        commandUsage.OutputParser, stoppingToken)).Asset.Id;
                    finding.Asset = null;
                }
                else if (finding.AssetId == null && job.AssetId.HasValue)
                {
                    // Repository scans: findings belong to the scanned repository.
                    finding.AssetId = job.AssetId;
                }

                if (await duplicates.IsDuplicateAsync(finding))
                {
                    logger.LogInformation("Skipping duplicate finding: {Summary}", finding.Summary);
                    continue;
                }

                if (string.IsNullOrWhiteSpace(finding.Remediation))
                {
                    try
                    {
                        finding.Remediation = await aiService.GenerateRemediationAsync(
                            finding.Summary, job.ProjectId, job.UserId);
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, "Failed to generate remediation for {Summary}", finding.Summary);
                    }
                }

                // Autonomously triage the finding as it is discovered
                try
                {
                    finding.AiTriage = await aiService.TriageFindingAsync(
                        finding.Summary,
                        finding.Description ?? string.Empty,
                        job.ProjectId,
                        job.UserId);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Failed to triage finding {Summary}", finding.Summary);
                }

                db.Findings.Add(finding);
                numFindingsAdded++;
            }

            // A failure here loses the whole batch: let it propagate so it is not reported as added.
            await db.SaveChangesAsync(stoppingToken);

            if (numFindingsAdded > 0)
            {
                if (job.UserId is int findingsToUserId)
                {
                    var notification = new Notification
                    {
                        ToUserId = findingsToUserId,
                        Title = "New findings found",
                        Content =
                            $"A total of '{numFindingsAdded}' new findings have been found by the '{commandUsage.OutputParser}' command",
                        Status = "unread"
                    };
                    db.Notifications.Add(notification);
                }
                await db.SaveChangesAsync(stoppingToken);
            }
        }

        if (numHosts > 0 || numFindingsAdded > 0)
            await messageQueue.PublishAsync("notifications", new { type = "message" });

        return (numHosts, numFindingsAdded);
    }
}
