using FortyLife.Api.Configuration;
using FortyLife.Data;
using Microsoft.Extensions.Options;

namespace FortyLife.Api.Infrastructure;

internal static partial class DatabaseStartup
{
    /// <summary>
    /// Migrates, waiting for the server if it is not answering yet. Docker starts containers in any
    /// order on a restart, so the API waits rather than dying.
    /// </summary>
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "Waiting for the database to answer: {Reason}")]
    private static partial void Waiting(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "The database answered after {Seconds}s.")]
    private static partial void Answered(ILogger logger, long seconds);
}
