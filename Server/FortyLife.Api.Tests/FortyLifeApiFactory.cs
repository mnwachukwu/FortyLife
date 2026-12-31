using FortyLife.Application;
using FortyLife.Cards;
using FortyLife.TestSupport;
using FortyLife.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Pluperfect.Mail;

namespace FortyLife.Api.Tests;

/// <summary>
/// Hosts the real API over SQLite. It runs as Development, so cookies go over plain http and the
/// signing key is the library's derived development one.
/// </summary>
public sealed class FortyLifeApiFactory : WebApplicationFactory<Program>
{
    public const string Origin = "http://localhost:6210";

    public const string Password = "correct horse battery staple";

    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    /// <summary>Every message the API sent during the test.</summary>
    public FakeMailer Mail { get; } = new();

    /// <summary>The cards the API can resolve. Empty until a test calls <c>With</c>.</summary>
    public FakeCardSource Cards { get; } = new();

    public FortyLifeApiFactory() => _connection.Open();

    /// <summary>Cheap work factors: these tests are about the flow, not the cost of a hash.</summary>
    private static readonly PasswordHashingOptions Cheap = new()
    {
        MemoryKib = 1024,
        Iterations = 1,
    };

    /// <summary>A client that keeps cookies across requests, as a browser does.</summary>
    public HttpClient NewBrowser() =>
        CreateDefaultClient(
            new Uri("http://localhost/"),
            new CookieContainerHandler(),
            new RedirectHandler());

    public async Task<User> AddUserAsync(
        string email = "matt@example.com",
        bool confirmed = true,
        string? password = null,
        string displayName = "Matt")
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FortyLifeDbContext>();

        var user = new User
        {
            Email = email,
            PasswordHash = new PasswordHasher(Cheap).Hash(password ?? Password),
            DisplayName = displayName,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            CreatedUtc = DateTimeOffset.UtcNow,
            EmailConfirmedUtc = confirmed ? DateTimeOffset.UtcNow : null,
        };

        db.Users.Add(user);
        await db.SaveChangesAsync();

        return user;
    }

    public async Task<T> WithDbAsync<T>(Func<FortyLifeDbContext, Task<T>> work)
    {
        ArgumentNullException.ThrowIfNull(work);

        await using var scope = Services.CreateAsyncScope();

        return await work(scope.ServiceProvider.GetRequiredService<FortyLifeDbContext>());
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment(Environments.Development);

        builder.ConfigureServices(services =>
        {
            // The seam Program leaves for exactly this.
            services.RemoveAll<IDatabaseHost>();
            services.AddSingleton<IDatabaseHost>(new SharedConnectionHost(_connection));

            services.RemoveAll<IPasswordHasher>();
            services.AddSingleton<IPasswordHasher>(new PasswordHasher(Cheap));

            services.RemoveAll<IMailer>();
            services.AddSingleton<IMailer>(Mail);

            // ⚠ Removed rather than left in place: the registered source reaches Scryfall over the
            // network, so an import test without this would depend on the internet and on whatever
            // Scryfall currently says a card is.
            services.RemoveAll<ICardSource>();
            services.AddSingleton<ICardSource>(Cards);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            _connection.Dispose();
        }
    }

    /// <summary>
    /// One in-memory database for the whole host. ⚠ Not <c>FortyLife.Data.Tests</c>'s host, which
    /// opens its own connection per instance — here every scope the API creates has to see the same
    /// database.
    /// </summary>
    private sealed class SharedConnectionHost(SqliteConnection connection) : IDatabaseHost
    {
        public void Configure(DbContextOptionsBuilder options, string connectionString)
        {
            ArgumentNullException.ThrowIfNull(options);

            options.UseSqlite(connection);
        }

        public async Task PrepareAsync(string connectionString, CancellationToken ct)
        {
            var options = new DbContextOptionsBuilder<FortyLifeDbContext>();

            Configure(options, connectionString);

            await using var db = new FortyLifeDbContext(options.Options);

            await db.Database.EnsureCreatedAsync(ct);
        }
    }
}
