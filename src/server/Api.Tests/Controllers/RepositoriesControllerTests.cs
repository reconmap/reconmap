using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Reconmap.Api.Application.Services;
using Reconmap.Api.Controllers;
using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;

namespace tests.Controllers;

public class RepositoriesControllerTests
{
    private sealed class StubRecommendations : IToolRecommendationService
    {
        public ToolRecommendationRequest? LastRequest { get; private set; }

        public Task<ToolRecommendationResponse> RecommendToolsAsync(ToolRecommendationRequest request)
        {
            LastRequest = request;
            return Task.FromResult(new ToolRecommendationResponse
            {
                Strategy = "Code audit",
                Recommendations =
                [
                    new ToolRecommendation { Order = 1, CommandId = "gitleaks", CommandName = "Gitleaks", UsageId = "gitleaks-dir-sarif", ExecutablePath = "gitleaks", Arguments = "dir . --redact", Rationale = "secrets" },
                    new ToolRecommendation { Order = 2, CommandId = "semgrep", CommandName = "Semgrep", UsageId = "semgrep-sarif", ExecutablePath = "semgrep", Arguments = "--sarif -o results.sarif", Rationale = "sast" }
                ]
            });
        }
    }

    private static readonly Guid ProjectId = TestIds.Of(1);

    private static async Task<AppDbContext> DbWithProject()
    {
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);
        db.Projects.Add(new Project { Id = ProjectId, Name = "P" });
        await db.SaveChangesAsync();
        return db;
    }

    private static readonly IRepositoryCredentialService Credentials =
        new RepositoryCredentialService(new EphemeralDataProtectionProvider());

    private static RepositoriesController CreateController(AppDbContext db, StubRecommendations? recommendations = null,
        string? username = null)
    {
        var controller = new RepositoriesController(db, new AssetUpsertService(db), Credentials,
            recommendations ?? new StubRecommendations(), new JobService(db, new RecordingQueue()))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        controller.HttpContext.Items["DbUser"] = new User { Id = 5 };
        if (username != null)
            controller.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("preferred_username", username), new Claim("azp", username.Replace("service-account-", ""))], "test"));
        return controller;
    }

    private static CreateRepositoryRequest NewRequest(string url = "https://github.com/acme/webapp.git") =>
        new() { ProjectId = ProjectId, Url = url };

    private static async Task<ProjectRepository> Create(AppDbContext db, CreateRepositoryRequest request)
    {
        var result = await CreateController(db).CreateOne(request);
        return (ProjectRepository)Assert.IsType<CreatedAtActionResult>(result).Value!;
    }

    [Fact]
    public async Task CreateOne_StoresRepositoryAndItsRepositoryAsset()
    {
        using var db = await DbWithProject();

        var repository = await Create(db, NewRequest());

        Assert.Equal("webapp", repository.Name);
        Assert.Equal("github", repository.Provider);
        Assert.Equal(RepositoryAuthTypes.None, repository.AuthType);
        var asset = await db.Assets.SingleAsync();
        Assert.Equal(repository.AssetId, asset.Id);
        Assert.Equal("repository", asset.Type);
        Assert.Equal("https://github.com/acme/webapp.git", asset.Name);
    }

    [Fact]
    public async Task CreateOne_AllowsManyRepositoriesPerProjectButNotTheSameUrlTwice()
    {
        using var db = await DbWithProject();
        await Create(db, NewRequest());
        await Create(db, NewRequest("git@gitlab.com:acme/api.git"));

        var duplicate = await CreateController(db).CreateOne(NewRequest());

        Assert.IsType<ConflictObjectResult>(duplicate);
        Assert.Equal(2, await db.ProjectRepositories.CountAsync());
    }

    [Theory]
    [InlineData("https://user:pass@github.com/acme/app.git")]
    [InlineData("ftp://example.com/app.git")]
    [InlineData("-uhttps://github.com/acme/app.git")]
    [InlineData("https://github.com/")]
    [InlineData("")]
    public async Task CreateOne_RejectsInvalidUrls(string url)
    {
        using var db = await DbWithProject();

        var result = await CreateController(db).CreateOne(NewRequest(url));

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(db.ProjectRepositories);
    }

    [Fact]
    public async Task CreateOne_TokenAuthRequiresHttpsAndAToken()
    {
        using var db = await DbWithProject();
        var controller = CreateController(db);

        var overSsh = await controller.CreateOne(new CreateRepositoryRequest
            { ProjectId = ProjectId, Url = "git@github.com:acme/app.git", AuthType = "token", AuthToken = "t" });
        var noToken = await controller.CreateOne(new CreateRepositoryRequest
            { ProjectId = ProjectId, Url = "https://github.com/acme/app.git", AuthType = "token" });
        var badType = await controller.CreateOne(new CreateRepositoryRequest
            { ProjectId = ProjectId, Url = "https://github.com/acme/app.git", AuthType = "password" });

        Assert.IsType<BadRequestObjectResult>(overSsh);
        Assert.IsType<BadRequestObjectResult>(noToken);
        Assert.IsType<BadRequestObjectResult>(badType);
    }

    [Fact]
    public async Task Token_IsEncryptedAtRestAndNeverSerialised()
    {
        using var db = await DbWithProject();

        var repository = await Create(db, new CreateRepositoryRequest
            { ProjectId = ProjectId, Url = "https://github.com/acme/app.git", AuthType = "token", AuthToken = "ghp_secret" });

        var stored = await db.ProjectRepositories.SingleAsync();
        Assert.NotEqual("ghp_secret", stored.AuthToken);
        Assert.Equal("ghp_secret", Credentials.Unprotect(stored.AuthToken!));

        var json = JsonSerializer.Serialize(repository);
        Assert.DoesNotContain("ghp_secret", json);
        Assert.DoesNotContain(stored.AuthToken!, json);
        Assert.Contains("\"HasToken\":true", json);
    }

    [Fact]
    public async Task UpdateOne_KeepsTheTokenUnlessANewOneIsGivenAndDropsItWhenAuthChanges()
    {
        using var db = await DbWithProject();
        var repository = await Create(db, new CreateRepositoryRequest
            { ProjectId = ProjectId, Url = "https://github.com/acme/app.git", AuthType = "token", AuthToken = "first" });
        var controller = CreateController(db);

        Assert.IsType<OkObjectResult>(await controller.UpdateOne(repository.Id, new UpdateRepositoryRequest { Name = "renamed" }));
        var stored = await db.ProjectRepositories.SingleAsync();
        Assert.Equal("renamed", stored.Name);
        Assert.Equal("first", Credentials.Unprotect(stored.AuthToken!));

        await controller.UpdateOne(repository.Id, new UpdateRepositoryRequest { AuthToken = "second" });
        Assert.Equal("second", Credentials.Unprotect((await db.ProjectRepositories.SingleAsync()).AuthToken!));

        await controller.UpdateOne(repository.Id, new UpdateRepositoryRequest { AuthType = RepositoryAuthTypes.Runner });
        stored = await db.ProjectRepositories.SingleAsync();
        Assert.Equal(RepositoryAuthTypes.Runner, stored.AuthType);
        Assert.Null(stored.AuthToken);
    }

    [Fact]
    public async Task UpdateOne_ChangingTheUrlRenamesTheAsset()
    {
        using var db = await DbWithProject();
        var repository = await Create(db, NewRequest());

        await CreateController(db).UpdateOne(repository.Id, new UpdateRepositoryRequest { Url = "https://gitlab.com/acme/webapp.git" });

        var stored = await db.ProjectRepositories.SingleAsync();
        Assert.Equal("gitlab", stored.Provider);
        Assert.Equal("https://gitlab.com/acme/webapp.git", (await db.Assets.SingleAsync()).Name);
    }

    [Fact]
    public async Task CreateScan_QueuesACodeAuditWhoseJobsPointAtTheRepository()
    {
        using var db = await DbWithProject();
        var repository = await Create(db, NewRequest());
        var recommendations = new StubRecommendations();

        var result = await CreateController(db, recommendations).CreateScan(repository.Id, null);

        Assert.IsType<CreatedResult>(result);
        Assert.Equal("code_repo", recommendations.LastRequest!.TargetType);
        Assert.Equal(ScanObjectives.CodeAudit, recommendations.LastRequest.Objective);
        var run = await db.ScanRuns.Include(r => r.Tasks).SingleAsync();
        Assert.Equal(repository.Id, run.RepositoryId);
        Assert.Equal(repository.Url, run.Target);
        var jobs = await db.Jobs.ToListAsync();
        Assert.Equal(2, jobs.Count);
        Assert.All(jobs, j => Assert.Equal(repository.Id, j.RepositoryId));
        Assert.All(jobs, j => Assert.DoesNotContain("://", j.CommandLine));
    }

    [Fact]
    public async Task GetCloneCredentials_IsOnlyForTheRunnerOfARunningJob()
    {
        using var db = await DbWithProject();
        var repository = await Create(db, new CreateRepositoryRequest
            { ProjectId = ProjectId, Url = "https://github.com/acme/app.git", AuthType = "token", AuthUsername = "bot", AuthToken = "ghp_secret" });

        var asUser = await CreateController(db, username: "alice").GetCloneCredentials(repository.Id);
        Assert.IsType<ForbidResult>(asUser);

        var runner = CreateController(db, username: "service-account-runner-1");
        Assert.IsType<ForbidResult>(await runner.GetCloneCredentials(repository.Id));

        db.Runners.AddRange(new Runner { Id = 1, ClientId = "runner-1" }, new Runner { Id = 2, ClientId = "runner-2" });
        await CreateController(db).CreateScan(repository.Id, null);
        Assert.IsType<ForbidResult>(await runner.GetCloneCredentials(repository.Id));

        await new JobService(db, new RecordingQueue()).ClaimAsync(1);
        Assert.IsType<ForbidResult>(
            await CreateController(db, username: "service-account-runner-2").GetCloneCredentials(repository.Id));

        var ok = Assert.IsType<OkObjectResult>(await runner.GetCloneCredentials(repository.Id));
        var creds = Assert.IsType<RepositoryCloneCredentials>(ok.Value);
        Assert.Equal("ghp_secret", creds.Token);
        Assert.Equal("bot", creds.Username);
        Assert.Equal("https://github.com/acme/app.git", creds.Url);
    }

    [Fact]
    public async Task DeleteOne_CancelsQueuedJobsOfTheRepository()
    {
        using var db = await DbWithProject();
        var repository = await Create(db, NewRequest());
        await CreateController(db).CreateScan(repository.Id, null);

        Assert.IsType<NoContentResult>(await CreateController(db).DeleteOne(repository.Id));

        Assert.Empty(db.ProjectRepositories);
        Assert.All(db.Jobs, j => Assert.Equal(JobStatus.Cancelled, j.Status));
        Assert.Equal(ScanStatus.Failed, (await db.ScanRuns.SingleAsync()).Status);
    }

    [Fact]
    public async Task CreateScan_RefusesARepositoryWhoseAssetIsOutOfScope()
    {
        using var db = await DbWithProject();
        var repository = await Create(db, NewRequest("git@gitlab.com:acme/api.git"));
        var asset = await db.Assets.SingleAsync();
        asset.Scope = AssetScope.OutOfScope;
        await db.SaveChangesAsync();

        Assert.IsType<UnprocessableEntityObjectResult>(await CreateController(db).CreateScan(repository.Id, null));
        Assert.Empty(db.Jobs);
    }
}
