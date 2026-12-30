using System.Net;
using System.Text.Json.Serialization;
using FortyLife.Api.Configuration;
using FortyLife.Api.Infrastructure;
using FortyLife.Data;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using Pluperfect.HCaptcha;
using Pluperfect.Jwt;
using Pluperfect.Mail;

const string CorsPolicy = "FortyLife";

var builder = WebApplication.CreateBuilder(args);

// A no-op off systemd, so it costs nothing here. Without it, Type=notify in the unit times out and
// systemd restart-loops the service.
builder.Host.UseSystemd();

builder.Services.AddSingleton<IValidateOptions<CorsSettings>, CorsSettingsValidator>();
builder.Services.AddOptions<CorsSettings>()
    .Bind(builder.Configuration.GetSection(CorsSettings.Section))
    .ValidateOnStart();

// Without this the client address is whatever the immediate peer is - Caddy, or nothing at all over
// a socket. A rate limiter partitioning on that puts every visitor on the internet into one bucket,
// and the collection view counter credits every view on the site to one address. See
// ForwardedHeadersSettings for which peers are believed and why that differs by deployment.
builder.Services.AddOptions<ForwardedHeadersSettings>()
    .Bind(builder.Configuration.GetSection(ForwardedHeadersSettings.Section));

builder.Services.AddOptions<ForwardedHeadersOptions>()
    .Configure<IOptions<ForwardedHeadersSettings>>((forwarded, settings) =>
    {
        forwarded.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

        // Cleared rather than left at the defaults either way: the default lists hold the loopback
        // addresses, so leaving them would silently believe a header from localhost and nothing else.
        forwarded.KnownProxies.Clear();
        forwarded.KnownIPNetworks.Clear();

        // Named proxies mean a TCP hop, where only those addresses are believed. None means a Unix
        // socket, where no address can match and the socket's permissions are the boundary.
        foreach (var proxy in settings.Value.KnownProxies)
        {
            forwarded.KnownProxies.Add(IPAddress.Parse(proxy));
        }
    });

// Resolved through DI rather than read during registration: configuration read at registration time
// captures whatever happened to be composed at that moment, which under a test host is not the
// final value, and it fails silently while looking correct in source.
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

// MySQL for the application. Tests replace this one registration with a SQLite host, which is the
// whole of the seam: nothing else in the application knows which database it is talking to.
builder.Services.AddSingleton<IDatabaseHost, MySqlDatabaseHost>();
builder.Services.AddDbContext<FortyLifeDbContext>((provider, options) =>
    provider.GetRequiredService<IDatabaseHost>().Configure(
        options,
        provider.GetRequiredService<IOptions<DatabaseSettings>>().Value.FortyLife));

builder.Services.AddPluperfectMail(builder.Configuration);

// The second argument is the environment gate on the captcha bypass, and the third pair are the
// equivalent for the signing key and the cookie's Secure attribute. All default to the safe answer,
// so forgetting one fails closed. They are parameters rather than environment checks inside the
// libraries, because a library that reads its host behaves differently depending on who hosts it.
builder.Services.AddPluperfectHCaptcha(builder.Configuration, builder.Environment.IsDevelopment());
builder.Services.AddPluperfectJwt(
    builder.Configuration,
    allowDevelopmentKey: builder.Environment.IsDevelopment(),
    secureOrigin: !builder.Environment.IsDevelopment());

// Enums cross the wire as names, so the client gets a readable union type instead of an integer
// whose meaning lives in another repository.
builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

// JwtIssuer checks the signing key - present, and at least 32 bytes - in its constructor, and it is
// registered with TryAddSingleton, so nothing builds it until the first request that needs a token.
// Resolving it here turns "the first person to sign in gets a 500" into "the unit does not start",
// which is where systemd reports it. Development derives a key from the issuer, so this is inert
// there.
_ = app.Services.GetRequiredService<JwtIssuer>();

await DatabaseStartup.PrepareAsync(app.Services);

app.UseForwardedHeaders();

// CORS before authentication: a rejected preflight must still carry CORS headers, or the browser
// reports an opaque failure instead of the real one.
app.UseCors(CorsPolicy);
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
