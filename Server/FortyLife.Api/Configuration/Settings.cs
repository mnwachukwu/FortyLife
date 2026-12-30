using Microsoft.Extensions.Options;

namespace FortyLife.Api.Configuration;

/// <summary>Origins the browser may call this API from.</summary>
public sealed class CorsSettings
{
    public const string Section = "Cors";

    public string[] AllowedOrigins { get; init; } = [];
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
