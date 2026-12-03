using Reconmap.Api.Application.Commands;
using Reconmap.Api.Domain.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Linq;

namespace Reconmap.Api.Controllers;

[Route("api/commands/{commandId}/usages")]
[ApiController]
public class CommandUsagesController : ControllerBase
{
    [HttpGet]
    public IActionResult GetMany(string commandId)
    {
        var cmdDef = CommandDiscovery.FindById(commandId);
        if (cmdDef == null) return NotFound("Command not found");

        var usages = cmdDef.Usages.Select(u => u.ToEntity()).ToList();

        return Ok(usages);
    }

    [HttpGet("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetOne(string commandId, string id)
    {
        var usageDef = CommandDiscovery.FindUsageById(id);
        if (usageDef == null) return NotFound("Command usage not found");

        var usage = usageDef.ToEntity();

        return Ok(usage);
    }
}
