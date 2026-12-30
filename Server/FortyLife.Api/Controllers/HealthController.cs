using System.Reflection;
using FortyLife.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pluperfect.Mail;

namespace FortyLife.Api.Controllers;

[ApiController]
[Route("health")]
public sealed class HealthController(
    FortyLifeDbContext database,
    IOptions<PluperfectMailOptions> mail,
    IHostEnvironment environment) : ControllerBase
{
    /// <summary>From the running assembly, so a deploy cannot report a commit it did not write.</summary>
    private static readonly string Build =
        typeof(HealthController).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? "unknown";

    [HttpGet]
    public IActionResult Get() => Ok(new
    {
        status = "ok",
        build = Build,
        utc = DateTimeOffset.UtcNow,
    });

    /// <summary>
    /// Readiness. <c>503</c> only for unhealthy; degraded means expected but worth knowing, such as a
    /// box outside Development whose mail goes to disk.
    /// </summary>
    [HttpGet("ready")]
    public async Task<IActionResult> Ready(CancellationToken cancellationToken)
    {
        var databaseReachable = await database.Database.CanConnectAsync(cancellationToken);

        var delivers = !string.IsNullOrWhiteSpace(mail.Value.ServerToken)
            && string.IsNullOrWhiteSpace(mail.Value.PickupDirectory)
            && string.IsNullOrWhiteSpace(mail.Value.MailpitUrl);
        var mailDegraded = !delivers && !environment.IsDevelopment();

        var status = !databaseReachable ? "unhealthy"
            : mailDegraded ? "degraded"
            : "ok";

        var body = new
        {
            status,
            build = Build,
            utc = DateTimeOffset.UtcNow,
            checks = new
            {
                database = databaseReachable ? "ok" : "unreachable",
                mail = delivers ? "delivers" : "accepts and delivers nothing",
            },
        };

        return databaseReachable ? Ok(body) : StatusCode(StatusCodes.Status503ServiceUnavailable, body);
    }
}
