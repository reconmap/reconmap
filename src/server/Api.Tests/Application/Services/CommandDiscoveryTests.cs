using System.Linq;
using Reconmap.Api.Application.Commands;
using Reconmap.Api.Application.Services;
using Reconmap.Api.Domain.Entities;
using Xunit;

namespace tests.Application.Services;

public class CommandDiscoveryTests
{
    // Scheduled commands and scan tasks reference these ids, so the catalog must keep them.
    public static TheoryData<string, string> LegacyIds => new()
    {
        { "nmap", "nmap-tcp-syn" },
        { "shcheck", "shcheck-headers" },
        { "subfinder", "subfinder-subdomains" },
        { "testssl", "testssl-scan" },
        { "bandit", "bandit-sarif" },
        { "gitleaks", "gitleaks-dir-sarif" },
        { "sarif", "sarif-gosec" },
        { "semgrep", "semgrep-sarif" },
        { "snyk", "snyk-test-sarif" },
        { "trivy", "trivy-fs-sarif" },
        { "syft", "syft-dir-cyclonedx" },
        { "generic-llm", "generic-llm-parse" },
    };

    [Theory]
    [MemberData(nameof(LegacyIds))]
    public void LegacyCommandAndUsageIdsStillResolve(string commandId, string usageId)
    {
        Assert.NotNull(CommandDiscovery.FindById(commandId));
        var usage = CommandDiscovery.FindUsageById(usageId);
        Assert.NotNull(usage);
        Assert.Equal(commandId, usage.CommandId);
    }

    [Fact]
    public void ShippedCatalogIsTenTimesTheOriginalTwelveUsages()
    {
        Assert.True(CommandDiscovery.GetAll().Sum(c => c.Usages.Count) >= 120);
    }

    [Fact]
    public void EveryParserNameResolves()
    {
        var usages = CommandDiscovery.GetAll().SelectMany(c => c.Usages).Where(u => !string.IsNullOrEmpty(u.OutputParser));
        Assert.All(usages, u => Assert.True(CommandParserDiscovery.Exists(u.OutputParser!), $"{u.Id}: {u.OutputParser}"));
    }

    [Fact]
    public void EveryRecommendableUsageResolvesForEachTargetTypeOfItsCommand()
    {
        var samples = new Dictionary<string, string>
        {
            ["url"] = "https://example.com/app",
            ["domain"] = "example.com",
            ["hostname"] = "www.example.com",
            ["ip"] = "10.0.0.1",
            ["code_repo"] = "https://github.com/a/b.git",
        };

        foreach (var command in CommandDiscovery.GetAll())
        foreach (var type in command.TargetTypes)
        foreach (var usage in command.Usages.Where(u => u.Objectives.Length > 0))
        {
            var resolved = CommandArguments.Resolve(usage.Arguments, samples[type], type);
            Assert.True(resolved != null, $"{usage.Id} does not resolve for {type}");
            // The example itself must pass the guard the AI's adaptations go through.
            var check = ArgumentGuard.Check(command, usage, resolved, samples[type], type);
            Assert.True(check.Accepted, $"{usage.Id} ({type}): {check.Reason}");
        }
    }

    [Fact]
    public void ObjectivesAreKnown()
    {
        var objectives = CommandDiscovery.GetAll().SelectMany(c => c.Usages).SelectMany(u => u.Objectives).Distinct();
        Assert.All(objectives, o => Assert.Contains(o, ScanObjectives.All));
    }

    [Fact]
    public void EveryObjectiveHasARuleBasedDefaultForSomeTargetType()
    {
        var defaults = CommandDiscovery.GetAll().SelectMany(c => c.Usages).Where(u => u.IsDefault && !u.Intrusive).ToList();
        foreach (var objective in ScanObjectives.All.Where(o => o != ScanObjectives.FullReconnaissance))
            Assert.Contains(defaults, u => u.Objectives.Contains(objective));
    }

    [Fact]
    public void ExecutablePathComesFromTheCommand()
    {
        var usage = CommandDiscovery.FindUsageById("sarif-gosec");
        Assert.NotNull(usage);
        Assert.Equal("gosec", usage.ExecutablePath);
        Assert.Equal("sarif", usage.OutputParser);
    }
}
