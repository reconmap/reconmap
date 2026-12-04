using Microsoft.EntityFrameworkCore;
using Reconmap.Api.Application.Services;
using Reconmap.Api.Common.Messaging;
using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;

namespace tests.Application.Services;

public class ScanRunPipelineTests
{
    private sealed class RecordingQueue : IMessageQueue
    {
        public List<(string Queue, object? Message)> Published { get; } = [];

        public Task PublishAsync<T>(string queueName, T message)
        {
            Published.Add((queueName, message));
            return Task.CompletedTask;
        }

        public Task SubscribeAsync<T>(string queueName, Func<T, Task> handler, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    private static readonly Guid TemplateId = TestIds.Of(70);

    private static async Task<(AppDbContext Db, ScanRun Run)> DbWithRun(bool withTemplate = true)
    {
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Projects.Add(new Project { Id = TestIds.Of(1), Name = "P" });
        if (withTemplate)
        {
            db.Reports.Add(new Report { Id = TemplateId, IsTemplate = true, VersionName = "Default", VersionDescription = "d" });
            db.Attachments.Add(new Attachment { ParentType = "report", ParentId = TemplateId, FileName = "t.md", ClientFileName = "t.md" });
        }

        var run = new ScanRun { ProjectId = TestIds.Of(1), CreatedById = 5, Target = "example.com", TargetType = "domain", Objective = "o" };
        run.Tasks.Add(new ScanRunTask { Position = 1, CommandId = "nmap", CommandName = "Nmap", CommandUsageId = "nmap-tcp-syn" });
        run.Tasks.Add(new ScanRunTask { Position = 2, CommandId = "testssl", CommandName = "testssl", CommandUsageId = "testssl-scan" });
        db.ScanRuns.Add(run);
        await db.SaveChangesAsync();
        return (db, run);
    }

    [Fact]
    public async Task Advance_WaitsWhileToolsAreRunning()
    {
        var (db, run) = await DbWithRun();
        using var _ = db;
        run.Tasks[0].Status = ScanStatus.Succeeded;
        run.Tasks[1].Status = ScanStatus.Running;
        await db.SaveChangesAsync();
        var queue = new RecordingQueue();

        await ScanRunPipeline.AdvanceAsync(db, queue, run.Id);

        Assert.Equal(ScanStatus.Pending, run.Tasks[0].ParseStatus);
        Assert.Equal(ScanStatus.Pending, run.AggregateStatus);
        Assert.Empty(queue.Published);
    }

    [Fact]
    public async Task Advance_WaitsForParsesInProgress_AndSkipsToolsWithoutOutput()
    {
        var (db, run) = await DbWithRun();
        using var _ = db;
        run.Tasks.ForEach(t => t.Status = ScanStatus.Succeeded);
        ScanRunPipeline.MarkParseQueued(run.Tasks[0]);
        await db.SaveChangesAsync();
        var queue = new RecordingQueue();

        await ScanRunPipeline.AdvanceAsync(db, queue, run.Id);

        Assert.Equal(ScanStatus.Queued, run.Tasks[0].ParseStatus);
        Assert.Equal(ScanStatus.Skipped, run.Tasks[1].ParseStatus);
        Assert.Equal(ScanStatus.Pending, run.AggregateStatus);
        Assert.Empty(queue.Published);
    }

    [Fact]
    public async Task LastParse_AggregatesCountsAndQueuesTheReport()
    {
        var (db, run) = await DbWithRun();
        using var _ = db;
        run.Tasks.ForEach(t => t.Status = ScanStatus.Succeeded);
        run.Tasks.ForEach(ScanRunPipeline.MarkParseQueued);
        await db.SaveChangesAsync();
        var queue = new RecordingQueue();

        await ScanRunPipeline.SetParseStatusAsync(db, queue, run.Tasks[0].Id, ScanStatus.Succeeded, 3, 2);
        Assert.Equal(ScanStatus.Pending, run.AggregateStatus);

        await ScanRunPipeline.SetParseStatusAsync(db, queue, run.Tasks[1].Id, ScanStatus.Succeeded, 1, 4);

        Assert.Equal(ScanStatus.Succeeded, run.AggregateStatus);
        Assert.Equal(4, run.AssetsFound);
        Assert.Equal(6, run.FindingsFound);
        Assert.Equal(ScanStatus.Queued, run.ReportStatus);
        Assert.NotNull(run.ReportId);

        var report = await db.Reports.SingleAsync(r => r.Id == run.ReportId);
        Assert.False(report.IsTemplate);
        Assert.Equal(run.ProjectId, report.ProjectId);

        var (queueName, message) = Assert.Single(queue.Published);
        Assert.Equal("report-generation", queueName);
        var job = Assert.IsType<ReportGenerationJob>(message);
        Assert.Equal(run.Id, job.ScanRunId);
        Assert.Equal(TemplateId, job.ReportTemplateId);
        Assert.Equal(run.ReportId, job.ReportId);
        Assert.Equal(5, job.CreatedByUserId);
    }

    [Fact]
    public async Task Advance_IsIdempotentOnceAggregated()
    {
        var (db, run) = await DbWithRun();
        using var _ = db;
        run.Tasks.ForEach(t => { t.Status = ScanStatus.Succeeded; t.ParseStatus = ScanStatus.Succeeded; });
        await db.SaveChangesAsync();
        var queue = new RecordingQueue();

        await ScanRunPipeline.AdvanceAsync(db, queue, run.Id);
        await ScanRunPipeline.AdvanceAsync(db, queue, run.Id);

        Assert.Single(queue.Published);
        Assert.Single(db.Reports.Where(r => !r.IsTemplate));
    }

    [Fact]
    public async Task FailedParsesAreNotCounted_AndAllFailedSkipsTheReport()
    {
        var (db, run) = await DbWithRun();
        using var _ = db;
        run.Tasks.ForEach(t => { t.Status = ScanStatus.Succeeded; t.ParseStatus = ScanStatus.Running; });
        await db.SaveChangesAsync();
        var queue = new RecordingQueue();

        await ScanRunPipeline.SetParseStatusAsync(db, queue, run.Tasks[0].Id, ScanStatus.Failed, error: "bad xml");
        await ScanRunPipeline.SetParseStatusAsync(db, queue, run.Tasks[1].Id, ScanStatus.Failed, error: "bad json");

        Assert.Equal("bad xml", run.Tasks[0].ParseError);
        Assert.Equal(ScanStatus.Skipped, run.AggregateStatus);
        Assert.Equal(ScanStatus.Skipped, run.ReportStatus);
        Assert.Empty(queue.Published);
    }

    [Fact]
    public async Task WithoutTemplate_AggregatesButSkipsTheReport()
    {
        var (db, run) = await DbWithRun(withTemplate: false);
        using var _ = db;
        run.Tasks.ForEach(t => { t.Status = ScanStatus.Succeeded; t.ParseStatus = ScanStatus.Succeeded; t.FindingsFound = 1; });
        await db.SaveChangesAsync();
        var queue = new RecordingQueue();

        await ScanRunPipeline.AdvanceAsync(db, queue, run.Id);

        Assert.Equal(ScanStatus.Succeeded, run.AggregateStatus);
        Assert.Equal(2, run.FindingsFound);
        Assert.Equal(ScanStatus.Skipped, run.ReportStatus);
        Assert.Equal("No report template is available.", run.ReportError);
        Assert.Empty(queue.Published);
    }

    [Fact]
    public async Task SetReportStatus_RecordsTheOutcome()
    {
        var (db, run) = await DbWithRun();
        using var _ = db;

        await ScanRunPipeline.SetReportStatusAsync(db, run.Id, ScanStatus.Failed, "The report template has errors.");

        Assert.Equal(ScanStatus.Failed, run.ReportStatus);
        Assert.Equal("The report template has errors.", run.ReportError);
    }
}
