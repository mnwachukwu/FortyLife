using FortyLife.Api.Auth;
using FortyLife.Api.Configuration;
using FortyLife.Api.Infrastructure;
using FortyLife.Application;
using FortyLife.Cards;
using FortyLife.Data;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Pluperfect.HCaptcha;
using Pluperfect.Jwt;
using Pluperfect.Mail;
using System.Net;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;

namespace FortyLife.Api;

/// <summary>
/// The whole application, as services and as a pipeline.
/// </summary>
/// <remarks>
/// Composition only; the endpoints live in Controllers/, one file each. A method rather than
/// top-level statements so the Playwright host can register its own <see cref="IDatabaseHost"/>
/// before calling it.
/// </remarks>
public static class FortyLifeApi
{
    private const string CorsPolicy = "FortyLife";

    /// <summary>Registers every service the API needs.</summary>
    public static WebApplicationBuilder AddFortyLifeApi(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);



        // Development serves plain http, so its cookies drop the __Host- prefix and the Secure flag. The
        // session cookies, the antiforgery cookie, and AddPluperfectJwt all take this same answer.
        var secureOrigin = !builder.Environment.IsDevelopment();

        // A no-op off systemd. Without it, Type=notify in the unit times out and restart-loops the service.
        builder.Host.UseSystemd();

        builder.Services.AddSingleton<IValidateOptions<CorsSettings>, CorsSettingsValidator>();
        builder.Services.AddOptions<CorsSettings>()
            .Bind(builder.Configuration.GetSection(CorsSettings.Section))
            .ValidateOnStart();

        builder.Services.AddOptions<ForwardedHeadersSettings>()
            .Bind(builder.Configuration.GetSection(ForwardedHeadersSettings.Section));

        builder.Services.AddOptions<ForwardedHeadersOptions>()
            .Configure<IOptions<ForwardedHeadersSettings>>((forwarded, settings) =>
            {
                forwarded.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

                // The defaults hold the loopback addresses, which would silently believe only localhost.
                forwarded.KnownProxies.Clear();
                forwarded.KnownIPNetworks.Clear();

                foreach (var proxy in settings.Value.KnownProxies)
                {
                    forwarded.KnownProxies.Add(IPAddress.Parse(proxy));
                }
            });

        // Resolved through DI: configuration read during registration is read before the final sources are
        // in place, and fails silently while looking correct.
        builder.Services.AddCors();
        builder.Services.AddOptions<CorsOptions>()
            .Configure<IOptions<CorsSettings>>((cors, settings) => cors.AddPolicy(
                CorsPolicy,
                policy => policy
                    .WithOrigins(settings.Value.AllowedOrigins)
                    .AllowCredentials()
                    .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS")
                    .WithHeaders("Content-Type", "X-CSRF-TOKEN")));

        builder.Services.AddSingleton<IValidateOptions<DatabaseSettings>, DatabaseSettingsValidator>();
        builder.Services.AddOptions<DatabaseSettings>()
            .Bind(builder.Configuration.GetSection(DatabaseSettings.Section))
            .ValidateOnStart();

        // Tests replace this one registration with a SQLite host.
        // ⚠ TryAdd, so a host that registered its own IDatabaseHost first keeps it. That is how
        // the Playwright host substitutes SQLite without this file knowing SQLite exists.
        builder.Services.TryAddSingleton<IDatabaseHost, MySqlDatabaseHost>();
        builder.Services.AddDbContext<FortyLifeDbContext>((provider, options) =>
            provider.GetRequiredService<IDatabaseHost>().Configure(
                options,
                provider.GetRequiredService<IOptions<DatabaseSettings>>().Value.FortyLife));

        builder.Services.AddScryfall(builder.Configuration);
        builder.Services.AddScoped<ICardStore, DbCardStore>();
        builder.Services.AddCardCache(builder.Configuration);
        builder.Services.AddTcgPlayer(builder.Configuration);

        builder.Services.AddPluperfectMail(builder.Configuration);

        // The flags gate the captcha bypass and the development signing key on the environment, not on
        // configuration. All default to the safe answer.
        builder.Services.AddPluperfectHCaptcha(builder.Configuration, builder.Environment.IsDevelopment());
        builder.Services.AddPluperfectJwt(
            builder.Configuration,
            allowDevelopmentKey: builder.Environment.IsDevelopment(),
            secureOrigin: secureOrigin);

        // The library ships no store: the read, revoke and insert of a rotation have to be one transaction
        // against this application's own context.
        builder.Services.AddScoped<IRefreshTokenStore, DbRefreshTokenStore>();

        builder.Services.AddOptions<PasswordHashingOptions>()
            .Bind(builder.Configuration.GetSection(PasswordHashingOptions.Section))
            .ValidateOnStart();
        builder.Services.AddSingleton<IPasswordHasher>(provider =>
            new PasswordHasher(provider.GetRequiredService<IOptions<PasswordHashingOptions>>().Value));

        builder.Services.AddSingleton<IValidateOptions<SiteSettings>, SiteSettingsValidator>();
        builder.Services.AddOptions<SiteSettings>()
            .Bind(builder.Configuration.GetSection(SiteSettings.Section))
            .ValidateOnStart();

        builder.Services.AddSingleton<IValidateOptions<MailSettings>, MailSettingsValidator>();
        builder.Services.AddOptions<MailSettings>()
            .Bind(builder.Configuration.GetSection(MailSettings.Section))
            .ValidateOnStart();


        builder.Services.AddSingleton<AccountTokens>();
        builder.Services.AddScoped<AccountMail>();

        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<Sessions>();
        builder.Services.AddScoped<SignInService>();

        builder.Services.AddOptions<AuthOptions>()
            .Bind(builder.Configuration.GetSection(AuthOptions.Section))
            .ValidateOnStart();

        // Cookie-to-header: the cookie stays HttpOnly and the request token is handed to the client by
        // /auth/csrf, to be echoed as X-CSRF-TOKEN. A token the page could read from a cookie would protect
        // nothing, since anything that can read a cookie can also send it.
        builder.Services.AddAntiforgery(antiforgery =>
        {
            antiforgery.HeaderName = "X-CSRF-TOKEN";
            antiforgery.Cookie.Name = (secureOrigin ? CookieTransport.HostPrefix : string.Empty) + "flsrf";
            antiforgery.Cookie.HttpOnly = true;
            antiforgery.Cookie.SecurePolicy = secureOrigin ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
            antiforgery.Cookie.SameSite = SameSiteMode.Lax;
        });

        // One source of truth with the CORS policy: an origin allowed to make a state-changing request is
        // an origin the browser was told it could call from.
        builder.Services.AddSingleton(provider =>
            new AllowedOriginRegistry(provider.GetRequiredService<IOptions<CorsSettings>>().Value.AllowedOrigins));
        builder.Services.AddScoped<OriginFilter>();
        builder.Services.AddScoped(provider =>
            new AntiforgeryFilter(provider.GetRequiredService<IAntiforgery>(), "/auth/csrf"));

        // Per-IP, because the lockout counters on the user row only throttle accounts that exist. Without
        // this an attacker sweeps guessed addresses for free.
        builder.Services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddPolicy(RateLimitPolicies.Auth, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        // Read per request rather than captured at registration, so Auth:RateLimitPermit
                        // is honoured. A Playwright run drives a whole suite from one address and would
                        // otherwise trip the limiter partway through.
                        PermitLimit = context.RequestServices
                            .GetRequiredService<IOptions<AuthOptions>>().Value.RateLimitPermit,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    }));
        });

        // Deny by default: a route is open to anyone only with [AllowAnonymous], as the card, price, and
        // health routes are.
        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<ScryfallExceptionHandler>();
        builder.Services.AddExceptionHandler<TcgPlayerExceptionHandler>();

        builder.Services.AddControllers(mvc =>
            {
                mvc.Filters.AddService<AntiforgeryFilter>();
                mvc.Filters.AddService<OriginFilter>();
            })
            .AddJsonOptions(options =>
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        return builder;
    }

    /// <summary>Builds the request pipeline and prepares the database.</summary>
    public static async Task<WebApplication> UseFortyLifeApiAsync(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        // JwtIssuer checks the signing key in its constructor and is registered lazily, so without this the
        // service starts and fails for the first person who signs in.
        _ = app.Services.GetRequiredService<JwtIssuer>();

        await DatabaseStartup.PrepareAsync(app.Services);

        app.UseExceptionHandler();

        app.UseForwardedHeaders();

        // Before authentication: a rejected preflight must still carry CORS headers.
        app.UseCors(CorsPolicy);
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapControllers();

        return app;
    }
}
