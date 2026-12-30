using FortyLife.Api.Configuration;
using FortyLife.Data;
using Microsoft.Extensions.Options;

namespace FortyLife.Api.Infrastructure;

/// <summary>Brings the database up to date before the first request, waiting for it if need be.</summary>
/// <remarks>
/// ⚠ <c>depends_on</c> orders <c>docker compose up</c> and nothing else. Docker Desktop's start and
/// restart buttons, <c>docker restart</c>, and Docker bringing containers back after a reboot each
/// start a container on its own, in any order - and a database stopped uncleanly can take minutes to
/// recover. So the API waits rather than dying with "can't find the mysql server that's running".
/// <para>Only a server that is not answering is waited on. A refusal waiting cannot fix, such as a
/// wrong password, still fails at once.</para>
/// </remarks>
internal static partial class DatabaseStartup
{
    public static async Task PrepareAsync(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);

        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("FortyLife.Database");
        var host = services.GetRequiredService<IDatabaseHost>();
        var connectionString = services.GetRequiredService<IOptions<DatabaseSettings>>().Value.FortyLife;

        var waited = await DatabaseStart.WaitAsync(
            ct => host.PrepareAsync(connectionString, ct),
            DatabaseStart.Limit,
            DatabaseStart.Pause,
            ex => Waiting(logger, ex.Message),
            CancellationToken.None);

        if (waited is { } took)
        {
            Answered(logger, (long)took.TotalSeconds);
        }
    }

    // Logged once when the wait starts, not once per attempt, so a log read after a restart shows a
    // pause rather than a wall of failures.
    [LoggerMessage(Level = LogLevel.Warning, Message = "Waiting for the database to answer: {Reason}")]
    private static partial void Waiting(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "The database answered after {Seconds}s.")]
    private static partial void Answered(ILogger logger, long seconds);
}
