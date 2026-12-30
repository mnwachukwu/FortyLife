using Microsoft.Extensions.Options;

namespace FortyLife.Api.Configuration;

/// <summary>Origins the browser may call this API from.</summary>
public sealed class CorsSettings
{
    public const string Section = "Cors";

    public string[] AllowedOrigins { get; init; } = [];
}

/// <summary>Where the records live.</summary>
/// <remarks>
/// Set as <c>ConnectionStrings__FortyLife</c> in the environment on a box, and with
/// <c>dotnet user-secrets</c> on a development machine. Never in <c>appsettings.json</c>: it carries
/// a password.
/// </remarks>
public sealed class DatabaseSettings
{
    public const string Section = "ConnectionStrings";

    public string FortyLife { get; init; } = "";
}

/// <summary>Refuses to start without a database to connect to.</summary>
public sealed class DatabaseSettingsValidator : IValidateOptions<DatabaseSettings>
{
    public ValidateOptionsResult Validate(string? name, DatabaseSettings options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return string.IsNullOrWhiteSpace(options.FortyLife)
            ? ValidateOptionsResult.Fail(
                "ConnectionStrings:FortyLife is not configured. Set it as the "
                + "ConnectionStrings__FortyLife environment variable, or with dotnet user-secrets "
                + "on a development machine.")
            : ValidateOptionsResult.Success;
    }
}

/// <summary>Refuses a policy that would allow nothing.</summary>
/// <remarks>
/// Checked at startup rather than on the first request. A policy built from no usable origin allows
/// nothing, which from the browser's side is indistinguishable from a CORS bug and gets debugged as
/// one - so this stops the service where systemd reports it instead.
/// <para>A blank entry is refused as well as an empty list. A list length check alone passes
/// <c>Cors__AllowedOrigins__0=</c>, which is how an environment file actually gets this wrong.</para>
/// </remarks>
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

        var blank = Array.FindIndex(options.AllowedOrigins, string.IsNullOrWhiteSpace);

        return blank >= 0
            ? ValidateOptionsResult.Fail(
                $"{CorsSettings.Section}:AllowedOrigins[{blank}] is empty.")
            : ValidateOptionsResult.Success;
    }
}
