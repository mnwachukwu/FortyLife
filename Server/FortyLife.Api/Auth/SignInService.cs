using FortyLife.Application;
using FortyLife.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FortyLife.Api.Auth;

public sealed class AuthOptions
{
    public const string Section = "Auth";

    /// <summary>Failed attempts against one account before it locks.</summary>
    public int MaxFailedAttempts { get; init; } = 5;

    public int LockoutMinutes { get; init; } = 15;

    /// <summary>Auth requests allowed from one address per minute.</summary>
    public int RateLimitPermit { get; init; } = 20;
}

public enum SignInOutcome
{
    Succeeded,
    InvalidCredentials,
    LockedOut,
    NotConfirmed,
}

public sealed record SignInResult(SignInOutcome Outcome, User? User);

/// <summary>
/// Password sign-in with per-account lockout. ⚠ The lockout counters live on the user row, so they
/// only throttle attempts against accounts that exist — rate limiting on the auth routes is what
/// covers guesses at addresses that do not.
/// </summary>
public sealed partial class SignInService(
    FortyLifeDbContext db,
    IPasswordHasher passwords,
    Sessions sessions,
    IOptions<AuthOptions> options,
    TimeProvider time,
    ILogger<SignInService> logger)
{
    public async Task<SignInResult> PasswordSignInAsync(
        string email,
        string password,
        bool rememberMe,
        CancellationToken ct)
    {
        var normalized = Normalize(email);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == normalized, ct);
        var now = time.GetUtcNow();

        if (user is { LockoutEndUtc: not null } && user.LockoutEndUtc > now)
        {
            return new SignInResult(SignInOutcome.LockedOut, null);
        }

        // ⚠ An unknown address still costs a derivation: the hasher does decoy work for an absent
        // hash, so "no such account" does not answer measurably faster than "wrong password".
        var correct = passwords.Verify(password, user?.PasswordHash);

        if (user is null || !correct)
        {
            if (user is not null)
            {
                await RecordFailureAsync(user, now, ct);
            }

            return new SignInResult(SignInOutcome.InvalidCredentials, null);
        }

        if (passwords.NeedsRehash(user.PasswordHash))
        {
            Rehashed(logger, user.Id);
            user.PasswordHash = passwords.Hash(password);
        }

        user.FailedLoginCount = 0;
        user.LockoutEndUtc = null;

        if (user.EmailConfirmedUtc is null)
        {
            await db.SaveChangesAsync(ct);

            return new SignInResult(SignInOutcome.NotConfirmed, user);
        }

        await db.SaveChangesAsync(ct);
        await sessions.SignInAsync(user, rememberMe, ct);

        return new SignInResult(SignInOutcome.Succeeded, user);
    }

    public static string Normalize(string email)
    {
        ArgumentNullException.ThrowIfNull(email);

        return email.Trim().ToLowerInvariant();
    }

    private async Task RecordFailureAsync(User user, DateTimeOffset now, CancellationToken ct)
    {
        user.FailedLoginCount++;

        if (user.FailedLoginCount >= options.Value.MaxFailedAttempts)
        {
            user.LockoutEndUtc = now.AddMinutes(options.Value.LockoutMinutes);
            user.FailedLoginCount = 0;

            LockedOut(logger, user.Id, options.Value.LockoutMinutes);
        }

        await db.SaveChangesAsync(ct);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Account {UserId} is locked out for {Minutes} minutes.")]
    private static partial void LockedOut(ILogger logger, int userId, int minutes);

    [LoggerMessage(Level = LogLevel.Information, Message = "Upgraded the stored password hash for account {UserId}.")]
    private static partial void Rehashed(ILogger logger, int userId);
}
