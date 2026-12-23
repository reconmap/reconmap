using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Reconmap.Api.Common.Extensions;
using Reconmap.Api.Infrastructure.Persistence;
using Reconmap.Api.Infrastructure.Runners;

namespace Reconmap.Api.Controllers;

[Route("api/runners/channel")]
[ApiController]
public class RunnerChannelController(AppDbContext dbContext, RunnerChannel channel) : ControllerBase
{
    /// <summary>
    /// WebSocket on which a runner announces itself, claims jobs, renews their leases and reports their results,
    /// with protobuf messages. Only for the service accounts of registered runners.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status101SwitchingProtocols)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Connect()
    {
        var clientId = HttpContext.GetRunnerClientId();
        if (clientId == null) return Forbid();
        var runner = await dbContext.Runners.AsNoTracking().FirstOrDefaultAsync(r => r.ClientId == clientId);
        if (runner == null) return Forbid();
        if (!long.TryParse(User.FindFirst("exp")?.Value, CultureInfo.InvariantCulture, out var expiry)) return Forbid();

        if (!HttpContext.WebSockets.IsWebSocketRequest) return BadRequest("Expected a WebSocket request.");

        // Token validation tolerates this much difference between clocks, so the connection does too.
        var expiresAt = DateTimeOffset.FromUnixTimeSeconds(expiry) + TokenValidationParameters.DefaultClockSkew;
        using var socket = await HttpContext.WebSockets.AcceptWebSocketAsync();
        await channel.RunAsync(socket, runner.Id, expiresAt);
        return new EmptyResult();
    }
}
