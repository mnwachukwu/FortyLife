using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;

namespace FortyLife.Api.Auth;

/// <summary>
/// Confirmation and reset links, with nothing stored anywhere. After PokeStory's <c>SiteTokens</c>.
/// </summary>
/// <remarks>
/// A token is valid because it decrypts and has not expired, not because a row says so. Each purpose
/// gets its own protector, so a confirmation token cannot be replayed as a password reset.
/// ⚠ All of it breaks when the Data Protection key ring changes, which is why the ring has to be
/// persisted to a fixed path — the failure is silent and looks like every link being rejected.
/// </remarks>
public sealed class AccountTokens
{
    /// <summary>Unit separator. Cannot occur in an email address, so no escaping.</summary>
    private const char Separator = '\u001f';

    private readonly ITimeLimitedDataProtector _confirmEmail;
    private readonly ITimeLimitedDataProtector _resetPassword;

    public AccountTokens(IDataProtectionProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);

        _confirmEmail = provider.CreateProtector("FortyLife.v1.ConfirmEmail").ToTimeLimitedDataProtector();
        _resetPassword = provider.CreateProtector("FortyLife.v1.ResetPassword").ToTimeLimitedDataProtector();
    }

    /// <summary>Seven days: long enough to survive a spam folder and a weekend.</summary>
    public string IssueEmailConfirmation(string email) =>
        _confirmEmail.Protect(email, TimeSpan.FromDays(7));

    public string? ReadEmailConfirmation(string token) => TryUnprotect(_confirmEmail, token);

    /// <summary>Two hours, and bound to the password it was issued against.</summary>
    public string IssuePasswordReset(string email, string? currentHash) =>
        _resetPassword.Protect(
            string.Join(Separator, email, Fingerprint(currentHash)),
            TimeSpan.FromHours(2));

    /// <summary>
    /// Who the token is for, or null if it is expired or forged. ⚠ A token that reads is not yet a
    /// token that may be used — follow with <see cref="MatchesCurrentPassword"/>.
    /// </summary>
    public PasswordReset? ReadPasswordReset(string token)
    {
        var parts = TryUnprotect(_resetPassword, token)?.Split(Separator);

        return parts is { Length: 2 } ? new PasswordReset(parts[0], parts[1]) : null;
    }

    /// <summary>
    /// Whether the password is still the one this token was issued against. False once the reset has
    /// been used, because using it changed the hash. That is the whole single-use mechanism.
    /// </summary>
    public static bool MatchesCurrentPassword(PasswordReset reset, string? currentHash)
    {
        ArgumentNullException.ThrowIfNull(reset);

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(reset.Fingerprint),
            Encoding.UTF8.GetBytes(Fingerprint(currentHash)));
    }

    /// <param name="Fingerprint">A digest of the password hash at issue time, never the hash.</param>
    public sealed record PasswordReset(string Email, string Fingerprint);

    private static string Fingerprint(string? hash) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(hash ?? string.Empty)))[..16];

    /// <summary>
    /// Unprotects, or null. Expiry, tampering, a truncated link, and a token from a previous key
    /// ring all mean the same thing to a caller: this token is not good.
    /// </summary>
    private static string? TryUnprotect(ITimeLimitedDataProtector protector, string token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        try
        {
            return protector.Unprotect(token);
        }
        catch (CryptographicException)
        {
            return null;
        }
        catch (FormatException)
        {
            // Not base64url at all — a mail client wrapped the link, or somebody pasted half of it.
            return null;
        }
    }
}
