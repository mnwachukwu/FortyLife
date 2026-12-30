using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FortyLife.Data.Tests;

/// <summary>
/// Stands SQLite in for MySQL, whatever connection string the application is given. The schema comes
/// from <c>EnsureCreated</c>, so these tests check the model and not the migration SQL.
/// </summary>
public sealed class SqliteDatabaseHost : IDatabaseHost, IAsyncDisposable
{
    private readonly SqliteConnection _connection;

    public SqliteDatabaseHost()
    {
        // An in-memory database exists only while something is connected to it.
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
    }

    public void Configure(DbContextOptionsBuilder options, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(options);

        options.UseSqlite(_connection);
    }

    public async Task PrepareAsync(string connectionString, CancellationToken ct)
    {
        await using var db = NewContext();
        await db.Database.EnsureCreatedAsync(ct);
    }

    public FortyLifeDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<FortyLifeDbContext>();
        Configure(options, string.Empty);
        return new FortyLifeDbContext(options.Options);
    }

    public async ValueTask DisposeAsync() => await _connection.DisposeAsync();
}
