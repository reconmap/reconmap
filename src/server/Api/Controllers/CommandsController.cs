using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Reconmap.Api.Application.Commands;
using Reconmap.Api.Application.Services;
using Reconmap.Api.Common;
using Reconmap.Api.Common.Extensions;
using Reconmap.Api.Common.Messaging;
using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Reconmap.Api.Infrastructure.Http;

namespace Reconmap.Api.Controllers;

public class CommandProcessorJob
{
    public string CommandUsageId { get; set; } = string.Empty;
    public Guid ProjectId { get; set; }
    public int? UserId { get; set; }
    public string FilePath { get; set; } = string.Empty;

    /// <summary>For repository scans: the asset findings without a more specific asset attach to.</summary>
    public Guid? AssetId { get; set; }

    public Guid? RepositoryId { get; set; }
    public string? RepositoryUrl { get; set; }
    public string? RepositoryProvider { get; set; }
    public string? CommitSha { get; set; }

    /// <summary>Set when the output comes from a scan run task, so the parse is tracked on it.</summary>
    public int? ScanRunTaskId { get; set; }
}

[Route("api/[controller]")]
[ApiController]
public class CommandsController(
    AppDbContext dbContext,
    IMessageQueue messageQueue,
    ILogger<CommandsController> logger,
    IAttachmentStorage attachmentStorage,
    IOptions<StorageSettings> storageSettings)
    : ControllerBase
{
    private readonly AttachmentFilePath _attachmentFilePath = new();

    [HttpGet]
    public IActionResult GetMany()
    {
        var allCommands = CommandDiscovery.GetAll();

        var results = allCommands.Select(c => c.ToEntity()).ToList();

        return Ok(new
        {
            pageCount = 1,
            totalCount = results.Count,
            data = results
        });
    }

    [HttpGet("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetOne(string id)
    {
        var cmdDef = CommandDiscovery.FindById(id);
        if (cmdDef == null) return NotFound();

        var command = cmdDef.ToEntity();

        return Ok(command);
    }

    [HttpGet("output-parsers")]
    public IActionResult GetOutputParsers()
    {
        var result = CommandParserDiscovery.Discover(HttpContext.RequestServices)
            .Select(i => new
            {
                name = i.Name,
                code = i.Name.ToLowerInvariant()
            });

        return Ok(result);
    }

    [HttpPost("outputs")]
    [UploadLimits(UploadType.CommandOutput)]
    public async Task<IActionResult> UploadOutput()
    {
        var form = await Request.ReadFormAsync();
        var commandUsageId = form["commandUsageId"].ToString();

        var resultFile = form.Files["resultFile"];
        if (resultFile == null) return BadRequest("Missing resultFile");
        if (resultFile.Length > storageSettings.Value.Uploads.EffectiveMaxCommandOutputBytes)
            return StatusCode(StatusCodes.Status413PayloadTooLarge,
                new { message = "The command output exceeds the maximum upload size." });

        var usage = CommandDiscovery.FindUsageById(commandUsageId);
        if (usage == null) return NotFound("Command usage not found");

        var command = CommandDiscovery.FindById(usage.CommandId);
        if (command == null) return NotFound("Command not found");

        int? userId = null;
        try
        {
            userId = HttpContext.GetCurrentUser()!.Id;
        }
        catch
        {
            logger.LogInformation("upload command: user not found");
        }

        var uniqueName = _attachmentFilePath.GenerateFileName(Path.GetExtension(resultFile.FileName));

        await using (var stream = resultFile.OpenReadStream())
        {
            await attachmentStorage.SaveFileAsync(uniqueName, stream);
        }

        var attachment = new Attachment
        {
            CreatedById = userId,
            ParentType = "command",
            ParentId = Guid.Empty,
            ClientFileName = resultFile.FileName,
            FileName = uniqueName,
            FileSize = (int)resultFile.Length, // bounded by EffectiveMaxCommandOutputBytes <= int.MaxValue
            FileMimeType = UploadContentTypes.FromFileName(resultFile.FileName),
            FileHash = await attachmentStorage.GetFileHashAsync(uniqueName)
        };

        await dbContext.Attachments.AddAsync(attachment);
        await dbContext.SaveChangesAsync();

        if (!form.TryGetValue("projectId", out var projectIdValue) ||
            !Guid.TryParse(projectIdValue, out var parsedProjectId))
        {
            return BadRequest("A project is required to save the findings.");
        }

        var job = new CommandProcessorJob
        {
            CommandUsageId = commandUsageId,
            ProjectId = parsedProjectId,
            UserId = userId,
            FilePath = uniqueName
        };

        if (form.TryGetValue("repositoryId", out var repositoryIdValue) &&
            Guid.TryParse(repositoryIdValue, out var repositoryId))
        {
            var repository = await dbContext.ProjectRepositories.AsNoTracking()
                .FirstOrDefaultAsync(r => r.Id == repositoryId && r.ProjectId == parsedProjectId);
            if (repository == null) return BadRequest("Repository not found in this project.");

            job.RepositoryId = repository.Id;
            job.AssetId = repository.AssetId;
            job.RepositoryUrl = repository.Url;
            job.RepositoryProvider = repository.Provider;
            var commitSha = form["commitSha"].ToString().Trim().ToLowerInvariant();
            if (commitSha.Length is >= 7 and <= 64 && commitSha.All(Uri.IsHexDigit)) job.CommitSha = commitSha;
        }

        if (form.TryGetValue("scanRunTaskId", out var scanRunTaskIdValue) &&
            int.TryParse(scanRunTaskIdValue, out var scanRunTaskId))
        {
            var scanRunTask = await dbContext.ScanRunTasks
                .FirstOrDefaultAsync(t => t.Id == scanRunTaskId &&
                                          dbContext.ScanRuns.Any(r => r.Id == t.ScanRunId && r.ProjectId == parsedProjectId));
            if (scanRunTask == null) return BadRequest("Scan task not found in this project.");

            ScanRunPipeline.MarkParseQueued(scanRunTask);
            await dbContext.SaveChangesAsync();
            job.ScanRunTaskId = scanRunTask.Id;
        }

        await messageQueue.PublishAsync("tasks", job);

        logger.LogInformation("pushed new job to tasks");

        return new JsonResult(new { success = true });
    }

    [HttpPost("recommend")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> RecommendTools(
        [FromBody] ToolRecommendationRequest request,
        [FromServices] IToolRecommendationService recommendationService)
    {
        var recommendations = await recommendationService.RecommendToolsAsync(request);
        return Ok(recommendations);
    }
}
