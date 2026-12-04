using Microsoft.EntityFrameworkCore;
using Reconmap.Api.Application.Services;
using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;

namespace tests.Application.Services;

public class FindingDuplicatesTests
{
    private static readonly Guid ProjectId = TestIds.Of(1);
    private static readonly Guid AssetId = TestIds.Of(2);

    private static AppDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static Finding Parsed(string summary, Guid? assetId = null) =>
        new() { ProjectId = ProjectId, AssetId = assetId ?? AssetId, Summary = summary, Risk = "medium" };

    [Theory]
    [InlineData("open")]
    [InlineData("closed")]
    public async Task StoredFinding_IsADuplicateWhateverItsStatus(string status)
    {
        using var db = CreateDbContext();
        var stored = Parsed("SQL injection");
        stored.Status = status;
        db.Findings.Add(stored);
        await db.SaveChangesAsync();

        Assert.True(await new FindingDuplicates(db).IsDuplicateAsync(Parsed("SQL injection")));
    }

    [Fact]
    public async Task RepeatWithinTheSameBatch_IsADuplicate()
    {
        using var db = CreateDbContext();
        var duplicates = new FindingDuplicates(db);

        Assert.False(await duplicates.IsDuplicateAsync(Parsed("Weak cipher")));
        Assert.True(await duplicates.IsDuplicateAsync(Parsed("Weak cipher")));
    }

    [Fact]
    public async Task SameSummaryOnAnotherAsset_IsNotADuplicate()
    {
        using var db = CreateDbContext();
        var duplicates = new FindingDuplicates(db);

        Assert.False(await duplicates.IsDuplicateAsync(Parsed("Weak cipher")));
        Assert.False(await duplicates.IsDuplicateAsync(Parsed("Weak cipher", TestIds.Of(3))));
    }
}
