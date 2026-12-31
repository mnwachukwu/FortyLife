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

/// <summary>Where the client is, so a mailed link points at a page rather than at the API.</summary>
public sealed class SiteSettings
{
    public const string Section = "Site";

    public string ClientBaseUrl { get; init; } = "";
}

public sealed class SiteSettingsValidator : IValidateOptions<SiteSettings>
{
    public ValidateOptionsResult Validate(string? name, SiteSettings options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return Uri.TryCreate(options.ClientBaseUrl, UriKind.Absolute, out _)
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"{SiteSettings.Section}:ClientBaseUrl must be an absolute URL, such as https://forty.life.");
    }
}

/// <summary>
/// Who application mail is from. The transport's own options carry only the transport; the address
/// is this application's.
/// </summary>
public sealed class MailSettings
{
    public const string Section = "Mail";

    public string From { get; init; } = "";

    public string FromDisplayName { get; init; } = "";
}

public sealed class MailSettingsValidator : IValidateOptions<MailSettings>
{
    public ValidateOptionsResult Validate(string? name, MailSettings options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return string.IsNullOrWhiteSpace(options.From)
            ? ValidateOptionsResult.Fail($"{MailSettings.Section}:From is not configured.")
            : ValidateOptionsResult.Success;
    }
}

/// <summary>
/// Where the contact form's mail goes.
/// </summary>
/// <remarks>
/// ⚠ Not validated at startup, and deliberately so: an unset recipient must not stop the API from
/// booting. The endpoint reports that it is unconfigured instead, the way TCGplayer does without
/// keys.
/// </remarks>
public sealed class ContactSettings
{
    public const string Section = "Contact";

    public string Recipient { get; init; } = "";

    public string? Bcc { get; init; }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Recipient);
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
