using Microsoft.Extensions.Options;

namespace FortyLife.Api.Configuration;

public sealed class CorsSettings
{
    public const string Section = "Cors";

    public string[] AllowedOrigins { get; init; } = [];
}

public sealed class CorsSettingsValidator : IValidateOptions<CorsSettings>
{
    public ValidateOptionsResult Validate(string? name, CorsSettings options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (options.AllowedOrigins.Length == 0)
        {
            return ValidateOptionsResult.Fail(
                $"{CorsSettings.Section}:AllowedOrigins must name at least one origin.");
        }

        // A length check alone passes Cors__AllowedOrigins__0=, which is how an environment file
        // gets this wrong.
        var blank = Array.FindIndex(options.AllowedOrigins, string.IsNullOrWhiteSpace);

        return blank >= 0
            ? ValidateOptionsResult.Fail($"{CorsSettings.Section}:AllowedOrigins[{blank}] is empty.")
            : ValidateOptionsResult.Success;
    }
}

/// <summary>
/// Peers whose <c>X-Forwarded-For</c> is believed. Empty believes anyone, which is correct only on a
/// Unix socket, where there is no peer address and the socket's permissions are the boundary.
/// </summary>
public sealed class ForwardedHeadersSettings
{
    public const string Section = "ForwardedHeaders";

    public string[] KnownProxies { get; init; } = [];
}

public sealed class DatabaseSettings
{
    public const string Section = "ConnectionStrings";

    public string FortyLife { get; init; } = "";
}

public sealed class DatabaseSettingsValidator : IValidateOptions<DatabaseSettings>
{
    public ValidateOptionsResult Validate(string? name, DatabaseSettings options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return string.IsNullOrWhiteSpace(options.FortyLife)
            ? ValidateOptionsResult.Fail(
                "ConnectionStrings:FortyLife is not configured. Set it as the "
                + "ConnectionStrings__FortyLife environment variable, or with dotnet user-secrets.")
            : ValidateOptionsResult.Success;
    }
}
