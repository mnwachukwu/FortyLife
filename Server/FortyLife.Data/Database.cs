using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace FortyLife.Data;

/// <summary>The database could not be reached, or refused.</summary>
public sealed class DatabaseException : Exception
{
    public DatabaseException()
    {
    }

    public DatabaseException(string message)
        : base(message)
    {
    }

    public DatabaseException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Whether the server is not answering at all, so waiting could fix it.</summary>
    public bool NotAnswering { get; init; }
}

/// <summary>
/// Waits for the database at startup.
/// </summary>
/// <remarks>
/// <para>⚠ <c>depends_on</c> orders <c>docker compose up</c> and nothing else. Docker Desktop's
/// start, stop and restart buttons, <c>docker restart</c>, and Docker bringing containers back
/// after a reboot each start a container on its own, in any order - and a database stopped
/// uncleanly can take minutes to recover. So the API waits rather than dying.</para>
///
/// <para>Only a server that is not answering is waited on. A refusal that waiting cannot fix, such
/// as a wrong password, still fails at once.</para>
/// </remarks>
public static class DatabaseStart
{
    public static readonly TimeSpan Limit = TimeSpan.FromMinutes(5);

    public static readonly TimeSpan Pause = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Runs <paramref name="prepare"/> until it succeeds, trying again while the server is not
    /// answering, for up to <paramref name="limit"/>.
    /// </summary>
    /// <returns>How long it waited, or null when the server answered at once.</returns>
    public static async Task<TimeSpan?> WaitAsync(
        Func<CancellationToken, Task> prepare,
        TimeSpan limit,
        TimeSpan pause,
        Action<DatabaseException> waiting,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(prepare);
        ArgumentNullException.ThrowIfNull(waiting);

        var started = Stopwatch.GetTimestamp();
        var waited = false;

        while (true)
        {
            try
            {
                await prepare(ct);
                return waited ? Stopwatch.GetElapsedTime(started) : null;
            }
            catch (DatabaseException ex) when (ex.NotAnswering && Stopwatch.GetElapsedTime(started) < limit)
            {
                // Logged once when the wait starts, not once per attempt, so a log read after a
                // restart shows a pause rather than a wall of failures.
                if (!waited)
                {
                    waiting(ex);
                    waited = true;
                }

                await Task.Delay(pause, ct);
            }
        }
    }

    /// <summary>Whether this exception, or one it wraps, is MySQL not answering at all.</summary>
    public static bool NotAnswering(Exception? ex)
    {
        for (; ex is not null; ex = ex.InnerException)
        {
            if (ex is MySqlException { ErrorCode: MySqlErrorCode.UnableToConnectToHost or MySqlErrorCode.ServerShutdown })
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>Where the application keeps its records. Tests stand a SQLite file in for MySQL.</summary>
public interface IDatabaseHost
{
    void Configure(DbContextOptionsBuilder options, string connectionString);

    /// <summary>Opens the database, making it when it is missing, and applies every migration.</summary>
    /// <exception cref="DatabaseException">The server could not be reached, or refused.</exception>
    Task PrepareAsync(string connectionString, CancellationToken ct);
}

/// <summary>MySQL, which is what the application itself always uses.</summary>
public sealed class MySqlDatabaseHost : IDatabaseHost
{
    private const uint ConnectSeconds = 10;

    public void Configure(DbContextOptionsBuilder options, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(options);

        options.UseMySql(connectionString, FortyLifeDbContext.ServerVersion);
    }

    public async Task PrepareAsync(string connectionString, CancellationToken ct)
    {
        MySqlConnectionStringBuilder target;
        try
        {
            target = new MySqlConnectionStringBuilder(connectionString) { ConnectionTimeout = ConnectSeconds };
        }
        catch (ArgumentException ex)
        {
            throw new DatabaseException($"MySQL cannot read the connection string: {ex.Message}", ex);
        }

        try
        {
            await using var probe = new MySqlConnection(target.ConnectionString);
            await probe.OpenAsync(ct);
        }
        catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.UnknownDatabase && !string.IsNullOrEmpty(target.Database))
        {
            await CreateAsync(target, ct);
        }
        catch (MySqlException ex)
        {
            throw new DatabaseException(ex.Message, ex)
            {
                NotAnswering = DatabaseStart.NotAnswering(ex),
            };
        }

        try
        {
            var options = new DbContextOptionsBuilder<FortyLifeDbContext>()
                .UseMySql(target.ConnectionString, FortyLifeDbContext.ServerVersion)
                .Options;

            await using var db = new FortyLifeDbContext(options);

            // One schema change on a slow disk can outlast the 30 seconds a query gets.
            db.Database.SetCommandTimeout(TimeSpan.FromMinutes(10));
            await db.Database.MigrateAsync(ct);
        }
        catch (Exception ex) when (Cause(ex) is { } cause)
        {
            throw new DatabaseException(
                $"MySQL refused to bring the database up to date: {cause.Message}",
                ex)
            {
                NotAnswering = DatabaseStart.NotAnswering(ex),
            };
        }
    }

    private static async Task CreateAsync(MySqlConnectionStringBuilder target, CancellationToken ct)
    {
        var server = new MySqlConnectionStringBuilder(target.ConnectionString) { Database = string.Empty };
        var name = target.Database.Replace("`", "``", StringComparison.Ordinal);

        try
        {
            await using var connection = new MySqlConnection(server.ConnectionString);
            await connection.OpenAsync(ct);

            await using var command = connection.CreateCommand();
            command.CommandText =
                $"CREATE DATABASE IF NOT EXISTS `{name}` CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci";
            await command.ExecuteNonQueryAsync(ct);
        }
        catch (MySqlException ex)
        {
            throw new DatabaseException($"MySQL would not create the database `{target.Database}`: {ex.Message}", ex)
            {
                NotAnswering = DatabaseStart.NotAnswering(ex),
            };
        }
    }

    private static MySqlException? Cause(Exception? ex)
    {
        for (; ex is not null; ex = ex.InnerException)
        {
            if (ex is MySqlException mysql)
            {
                return mysql;
            }
        }

        return null;
    }
}
