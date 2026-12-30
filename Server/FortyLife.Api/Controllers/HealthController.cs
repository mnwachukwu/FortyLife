using System.Reflection;
using FortyLife.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pluperfect.Mail;

namespace FortyLife.Api.Controllers;

/// <summary>Liveness, readiness, and which build is answering.</summary>
/// <remarks>
/// Bare <c>/health</c> rather than under any prefix: the API answers on its own host, so nothing
/// needs a path segment to say it is the API.
/// <para>The build comes from the running assembly, not from a file on disk, so a deploy that wrote
/// somewhere else cannot report the commit it meant to write.</para>
/// </remarks>
[ApiController]
[Route("health")]
public sealed class HealthController(
    FortyLifeDbContext database,
    IOptions<PluperfectMailOptions> mail,
    IHostEnvironment environment) : ControllerBase
{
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

    /// <summary>Whether this instance can actually do its job.</summary>
    /// <remarks>
    /// ⚠ A bare "ok" from a box that cannot reach its database is worse than no endpoint at all.
    /// <para><c>503</c> is returned only for <c>Unhealthy</c>. <c>Degraded</c> is for a state that is
    /// expected but worth knowing: outside Development, a mail transport that writes to disk or hands
    /// messages to Mailpit accepts mail and delivers none, so the box must say so rather than report
    /// itself well.</para>
    /// </remarks>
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
