using Microsoft.EntityFrameworkCore;
using Reconmap.Api.Application.Services;
using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;

namespace tests.Application.Services;

public class ScanScopeTests
{
    private readonly AppDbContext _db = new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private async Task<Asset> Add(string name, string scope = AssetScope.PendingReview, Asset? parent = null, string? note = null)
    {
        var asset = new Asset { ProjectId = TestIds.Of(1), Name = name, Scope = scope, ParentId = parent?.Id, ScopeNote = note };
        _db.Assets.Add(asset);
        await _db.SaveChangesAsync();
        return asset;
    }

    private Task<ScanScope> Load() => ScanScope.LoadAsync(_db, TestIds.Of(1));

    [Theory]
    [InlineData("example.com", "example.com", true)]
    [InlineData("example.com", "EXAMPLE.com:8443", true)]
    [InlineData("example.com", "https://example.com/admin", true)]
    [InlineData("example.com", "api.example.com", false)]
    [InlineData("example.com", "notexample.com", false)]
    [InlineData("10.0.0.0/24", "10.0.0.7", true)]
    [InlineData("10.0.0.0/24", "http://10.0.0.7:8080/", true)]
    [InlineData("10.0.0.0/24", "10.0.0.16/28", true)]
    [InlineData("10.0.0.0/24", "10.0.1.7", false)]
    [InlineData("10.0.0.5", "10.0.0.0/24", false)] // only part of the range: excluded per tool instead
    [InlineData("2001:db8::/32", "https://[2001:db8::1]/", true)]
    [InlineData("https://example.com/admin", "https://example.com/admin/users?id=1", true)]
    [InlineData("https://example.com/admin", "https://example.com/administrators", false)]
    [InlineData("https://example.com/admin", "https://example.com/", false)]
    [InlineData("https://example.com", "http://example.com:8080/", false)]
    [InlineData("https://example.com", "example.com", false)]
    [InlineData("git@github.com:acme/app.git", "git@github.com:acme/app.git", true)]
    public async Task BlocksTargetsInsideAnOutOfScopeAsset(string asset, string target, bool blocked)
    {
        await Add(asset, AssetScope.OutOfScope);

        Assert.Equal(blocked, (await Load()).FindBlockReason(target) != null);
    }

    [Fact]
    public async Task PendingAssetsAreAllowedAndProjectsDoNotAffectEachOther()
    {
        await Add("example.com");
        _db.Assets.Add(new Asset { ProjectId = TestIds.Of(2), Name = "example.com", Scope = AssetScope.OutOfScope });
        await _db.SaveChangesAsync();

        Assert.Null((await Load()).FindBlockReason("example.com"));
    }

    [Fact]
    public async Task NestedAssetsInheritTheClosestDecisionAndMayOverrideIt()
    {
        var domain = await Add("example.com", AssetScope.OutOfScope, note: "Third party");
        await Add("10.0.0.5", parent: domain);
        var allowed = await Add("10.0.0.6", AssetScope.InScope, domain);
        var port = await Add("8443/tcp", AssetScope.OutOfScope, allowed);
        await Add("/public", AssetScope.InScope, port);
        var scope = await Load();

        Assert.Equal("'10.0.0.5' is out of scope because of the asset 'example.com' (Third party).", scope.FindBlockReason("10.0.0.5"));
        Assert.Null(scope.FindBlockReason("10.0.0.6"));
        Assert.NotNull(scope.FindBlockReason("https://10.0.0.6:8443/"));
        Assert.Null(scope.FindBlockReason("https://10.0.0.6:8443/public/x"));
        Assert.NotNull(scope.FindBlockReason(port.Id));
    }

    [Fact]
    public async Task TheMostSpecificAssetWinsAndTiesAreOutOfScope()
    {
        await Add("10.0.0.0/8", AssetScope.InScope);
        await Add("10.0.0.0/24", AssetScope.OutOfScope);
        await Add("10.0.0.9", AssetScope.InScope);
        var parent = await Add("a.example.com");
        await Add("10.0.0.10", AssetScope.InScope, parent);
        await Add("10.0.0.10", AssetScope.OutOfScope);
        var scope = await Load();

        Assert.Null(scope.FindBlockReason("10.0.1.1"));
        Assert.NotNull(scope.FindBlockReason("10.0.0.8"));
        Assert.Null(scope.FindBlockReason("10.0.0.9"));
        Assert.NotNull(scope.FindBlockReason("10.0.0.10"));
    }

    [Theory]
    [InlineData("nmap", "nmap -oX - 10.0.0.0/24", "nmap -oX - 10.0.0.0/24 --exclude 10.0.0.5")]
    [InlineData("nmap", "nmap 10.0.0.1-20 -oX -", "nmap 10.0.0.1-20 -oX - --exclude 10.0.0.5")]
    [InlineData("nmap", "nmap 10.0.0.*", "nmap 10.0.0.* --exclude 10.0.0.5")]
    [InlineData("nmap", "nmap --exclude 10.0.0.9 10.0.0.0/24", "nmap --exclude 10.0.0.9,10.0.0.5 10.0.0.0/24")]
    [InlineData("nmap", "nmap 10.0.0.0/24 --exclude 10.0.0.5", "nmap 10.0.0.0/24 --exclude 10.0.0.5")]
    [InlineData("naabu", "naabu -host 10.0.0.0/24 -json", "naabu -host 10.0.0.0/24 -json -exclude-hosts 10.0.0.5")]
    [InlineData("nmap", "nmap -p 80,443 10.0.1.0/24", "nmap -p 80,443 10.0.1.0/24")]
    [InlineData("nmap", "nmap 10.0.0.4,10.0.0.5", null)]
    [InlineData("curl", "curl --url=http://10.0.0.5/x", null)]
    [InlineData("testssl", "testssl 10.0.0.0/24", null)] // cannot skip addresses
    [InlineData(null, "nmap 10.0.0.0/24", null)]
    public async Task Apply_ExcludesAddressesFromRangesOrRefusesTheCommand(string? commandId, string line, string? expected)
    {
        await Add("10.0.0.5", AssetScope.OutOfScope);

        var result = (await Load()).Apply(commandId, line);

        Assert.Equal(expected, result.CommandLine);
        Assert.Equal(expected == null, result.Error != null);
    }

    [Fact]
    public async Task Apply_RefusesCommandLinesThatWouldNotFit()
    {
        for (var i = 1; i < 200; i++) await Add($"10.0.0.{i}", AssetScope.OutOfScope);

        Assert.NotNull((await Load()).Apply("nmap", "nmap 10.0.0.0/24").Error);
    }
}
