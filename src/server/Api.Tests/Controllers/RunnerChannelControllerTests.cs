using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Reconmap.Api.Controllers;
using Reconmap.Api.Domain.Entities;
using Reconmap.Api.Infrastructure.Persistence;

namespace tests.Controllers;

public class RunnerChannelControllerTests
{
    [Theory]
    [InlineData("service-account-client-a", "client-a", typeof(BadRequestObjectResult))] // allowed, but not a WebSocket
    [InlineData("alice", "client-a", typeof(ForbidResult))] // a person, whatever the client
    [InlineData("service-account-other", "other", typeof(ForbidResult))] // a machine client that is not a registered runner
    public async Task OnlyRegisteredRunnersCanConnect(string username, string azp, Type expected)
    {
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Runners.Add(new Runner { Id = 1, Name = "A", ClientId = "client-a" });
        await db.SaveChangesAsync();
        var controller = new RunnerChannelController(db, null!)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim("preferred_username", username), new Claim("azp", azp), new Claim("exp", "4102444800")], "test"))
                }
            }
        };

        Assert.IsType(expected, await controller.Connect());
    }
}
