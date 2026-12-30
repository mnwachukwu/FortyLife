using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FortyLife.Data.Tests;

/// <summary>
/// Stands a SQLite database in for MySQL, whatever connection string the application is told to use.
/// </summary>
/// <remarks>
/// <para>This is the whole of the test database story: the application registers
/// <see cref="MySqlDatabaseHost"/> and a test replaces that one registration with this. Nothing in
/// the application knows which database it is talking to, so a test needs no database server, no
/// user, no password, and no environment variable, and a fresh clone runs them.</para>
///
/// <para>⚠ The schema comes from <c>EnsureCreated</c>, which builds it from the model rather than by
/// running the migrations. So these tests check the model; they do not check that the migration SQL
/// produces the same shape. A migration is verified by applying it to a real MySQL, which is a
/// deployment step rather than a test.</para>
///
/// <para>The connection is held open for the lifetime of the host because a SQLite in-memory
/// database exists only while something is connected to it: close the last connection and the schema
/// and every row go with it.</para>
/// </remarks>
public sealed class SqliteDatabaseHost : IDatabaseHost, IAsyncDisposable
{
    private readonly SqliteConnection _connection;

    public SqliteDatabaseHost()
    {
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

    /// <summary>A context over this host's database.</summary>
    public FortyLifeDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<FortyLifeDbContext>();
        Configure(options, string.Empty);
        return new FortyLifeDbContext(options.Options);
    }

    public async ValueTask DisposeAsync() => await _connection.DisposeAsync();
}
