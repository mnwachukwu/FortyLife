using FortyLife.Api;
using FortyLife.Application;
using FortyLife.Cards;
using FortyLife.Data;
using FortyLife.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Pluperfect.Mail;

namespace FortyLife.E2E.Host;

/// <summary>
/// The real API on a real port, over a SQLite file, with Scryfall faked and the captcha bypassed.
/// Playwright starts this; nothing else does.
/// </summary>
/// <remarks>
/// The substitutions match <c>FortyLifeApiFactory</c>'s, so a spec and a server test look at the same
/// application. ⚠ Every one of them is registered before <c>AddFortyLifeApi</c>, which uses
/// <c>TryAdd</c> for the database host — the first registration wins and the real app needs no
/// knowledge of SQLite.
/// </remarks>
internal static class Runner
{
    private const string Api = "http://localhost:6215";

    private const string Client = "http://localhost:6214";

    public static async Task Main(string[] args)
    {
        var directory = Path.Combine(Path.GetTempPath(), "fortylife-e2e", Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(directory);

        // Pooling=False so no context keeps the file open, which is what lets the directory be deleted.
        var sqlite = $"Data Source={Path.Combine(directory, "fortylife.db")};Pooling=False";

        try
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                Args = args,

                // Development bypasses the captcha and derives a signing key, as the dev container does.
                EnvironmentName = Environments.Development,
            });

            // ⚠ Added last, so it outranks every other source including this machine's user secrets,
            // which Development loads. Without blanking the connection string a developer's own MySQL
            // would be registered and the run would quietly go against it.
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                // A placeholder so the settings validator passes. The SQLite host ignores the value.
                ["ConnectionStrings:FortyLife"] = "Server=e2e.invalid;Database=fortylife;User=fl;Password=fl",
                ["Cors:AllowedOrigins:0"] = Client,

                // Issuer is [Required]; the signing key stays unset so the library derives an
                // ephemeral development one.
                ["Jwt:Issuer"] = "fortylife-e2e",
                ["Site:ClientBaseUrl"] = Client,
                // The bypass accepts every token, and the library honors it only where the
                // application allows it — Development, which is what this host runs as.
                ["HCaptcha:Bypass"] = "true",

                // ⚠ Pluperfect.Mail refuses to register without a transport — "Mail has no
                // transport. Set Mail:ServerToken to send through Postmark, or Mail:MailpitUrl to
                // hand messages to Mailpit instead." Nothing is ever dialled: IMailer is replaced
                // below, so the address only has to satisfy that check.
                ["Mail:ServerToken"] = string.Empty,
                ["Mail:MailpitUrl"] = "http://mailpit.e2e.invalid:8025",
                // High enough that a whole run's sign-ins do not trip the limiter: every spec comes
                // from one address, and the default 20 a minute runs out partway through.
                ["Auth:RateLimitPermit"] = "5000",
                ["Auth:MaxFailedAttempts"] = "50",

                ["Mail:From"] = "no-reply@forty.life.test",
                ["Mail:FromDisplayName"] = "Forty Life E2E",
            });

            builder.WebHost.UseUrls(Api);

            builder.Services.AddSingleton<IDatabaseHost>(new FileSqliteHost(sqlite));

            // Cheap work factors: a spec is about the flow, not the cost of a hash. A real Argon2 on a
            // cold server outruns Playwright's assertion timeout.
            builder.Services.AddSingleton<IPasswordHasher>(
                new PasswordHasher(new PasswordHashingOptions { MemoryKib = 1024, Iterations = 1 }));

            builder.AddFortyLifeApi();

            // ⚠ After AddFortyLifeApi, which registers both unconditionally. Without replacing the
            // card source a run would depend on the internet and on whatever Scryfall currently says
            // a card is; without replacing the mailer it would try to reach a Mailpit.
            builder.Services.RemoveAll<ICardSource>();
            builder.Services.AddSingleton<ICardSource>(Cards);

            builder.Services.RemoveAll<IMailer>();
            builder.Services.AddSingleton<IMailer>(Mail);

            var app = builder.Build();

            await app.UseFortyLifeApiAsync();

            // The two routes the real API does not have. One seeds the cards a search is expected to
            // find, which Scryfall would otherwise supply; the other hands back a confirmation or
            // reset code, which a person would read in their inbox.
            app.MapPost("/e2e/cards", (CardSeed seed) =>
            {
                Cards.With(seed.Name, seed.SetCode, seed.TcgPlayerId);

                return Results.NoContent();
            }).AllowAnonymous();

            app.MapGet("/e2e/mail/code", () => Mail.Sent.Count == 0
                ? Results.NotFound()
                : Results.Ok(new { code = Mail.LastCode() })).AllowAnonymous();

            await app.RunAsync();
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    /// <summary>The cards a spec can find. Scryfall is never reached.</summary>
    private static FakeCardSource Cards { get; } = new();

    /// <summary>Every message the API sent, so a spec can read the link out of one.</summary>
    private static FakeMailer Mail { get; } = new();

    /// <summary>What <c>POST /e2e/cards</c> takes.</summary>
    private sealed record CardSeed(string Name, string SetCode = "lea", int? TcgPlayerId = null);

    /// <summary>
    /// SQLite over a file, so every scope the API opens sees the same database and the run leaves
    /// nothing behind. ⚠ Not the unit tests' in-memory host, which lives only while one connection is
    /// held open.
    /// </summary>
    private sealed class FileSqliteHost(string connectionString) : IDatabaseHost
    {
        public void Configure(DbContextOptionsBuilder options, string ignored)
        {
            ArgumentNullException.ThrowIfNull(options);

            options.UseSqlite(connectionString);
        }

        public async Task PrepareAsync(string ignored, CancellationToken ct)
        {
            var options = new DbContextOptionsBuilder<FortyLifeDbContext>();

            Configure(options, string.Empty);

            await using var db = new FortyLifeDbContext(options.Options);

            await db.Database.EnsureCreatedAsync(ct);
        }
    }
}
