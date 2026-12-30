using System.Reflection;
using Microsoft.AspNetCore.Mvc;

namespace FortyLife.Api.Controllers;

/// <summary>Liveness, and which build is answering.</summary>
/// <remarks>
/// Bare <c>/health</c> rather than under any prefix: the API answers on its own host, so nothing
/// needs a path segment to say it is the API.
/// <para>The commit comes from the running assembly, not from a file on disk, so a deploy that wrote
/// somewhere else cannot report the commit it meant to write.</para>
/// </remarks>
[ApiController]
[Route("health")]
public sealed class HealthController : ControllerBase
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
}
