using System.ComponentModel.DataAnnotations;
using FortyLife.Api.Auth;
using FortyLife.Application;
using FortyLife.Data;
using Pluperfect.HCaptcha;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace FortyLife.Api.Controllers;

[ApiController]
[EnableRateLimiting(RateLimitPolicies.Auth)]
[Route("auth")]
public sealed class AuthController(
    FortyLifeDbContext db,
    SignInService signIn,
    Sessions sessions,
    AccountTokens tokens,
    AccountMail mail,
    IPasswordHasher passwords,
    ICaptchaVerifier captcha,
    IAntiforgery antiforgery,
    TimeProvider time) : ControllerBase
{
    /// <summary>
    /// Hands the client an antiforgery token to echo as <c>X-CSRF-TOKEN</c>. Anonymous, because a
    /// client needs one before it can log in.
    /// </summary>
    [HttpGet("csrf")]
    [AllowAnonymous]
    public IActionResult Csrf() =>
        Ok(new { token = antiforgery.GetAndStoreTokens(HttpContext).RequestToken });

    /// <summary>
    /// Who is signed in. Anonymous so the client can ask before it knows, and always an object
    /// rather than an empty 204 so the answer is one shape. The user is read again, so a deleted
    /// account reports signed out.
    /// </summary>
    [HttpGet("me")]
    [AllowAnonymous]
    public async Task<MeView> Me(CancellationToken ct)
    {
        if (User.Identity?.IsAuthenticated != true
            || await db.Users.FirstOrDefaultAsync(u => u.Id == User.UserId(), ct) is not { } user)
        {
            return new MeView(false, null, null, null, false);
        }

        return Describe(user);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<MeView>> Login(LoginRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        var result = await signIn.PasswordSignInAsync(request.Email, request.Password, request.RememberMe, ct);

        if (result.Outcome is not SignInOutcome.Succeeded)
        {
            // One shape for every failure, so the response cannot be used to discover which
            // addresses have accounts. The reason drives the client's copy, not triage.
            var reason = result.Outcome switch
            {
                SignInOutcome.LockedOut => "lockedOut",
                SignInOutcome.NotConfirmed => "notConfirmed",
                _ => "invalid",
            };

            return Unauthorized(new { reason });
        }

        return Describe(result.User!);
    }

    /// <summary>
    /// Trades the refresh cookie for a new pair.
    /// </summary>
    /// <remarks>
    /// ⚠ Anonymous by necessity: the reason to call this is that the access token has expired, so
    /// requiring one would make it reachable only when it is not needed. The refresh cookie is the
    /// credential. CSRF still applies, and a token comes from <c>/auth/csrf</c>, which is anonymous.
    /// Every failure answers the same 401 — a caller told its token was recognised but replayed
    /// learns that it guessed a real one.
    /// </remarks>
    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<ActionResult<MeView>> Refresh(CancellationToken ct)
    {
        if (await sessions.RefreshAsync(ct) is not { } user)
        {
            return Unauthorized(new { reason = "invalid" });
        }

        return Describe(user);
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await sessions.SignOutAsync(ct);

        return NoContent();
    }

    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!string.Equals(request.Password, request.ConfirmPassword, StringComparison.Ordinal))
        {
            ModelState.AddModelError(nameof(request.ConfirmPassword), "The passwords do not match.");
        }

        // ⚠ A failed challenge is an ordinary outcome, not an exception — and a verifier that cannot
        // reach hCaptcha reports failure too, because an unverifiable submission is not a verified
        // one. There is no score to threshold.
        if (!(await captcha.VerifyAsync(request.CaptchaToken ?? string.Empty, ct)).Success)
        {
            ModelState.AddModelError(nameof(request.CaptchaToken), "Captcha verification failed. Please try again.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var email = SignInService.Normalize(request.Email);

        if (await db.Users.AnyAsync(u => u.Email == email, ct))
        {
            ModelState.AddModelError(nameof(request.Email), "That email address already has an account.");

            return ValidationProblem(ModelState);
        }

        var user = new User
        {
            Email = email,
            PasswordHash = passwords.Hash(request.Password),
            DisplayName = request.DisplayName.Trim(),
            SecurityStamp = NewStamp(),
            CreatedUtc = time.GetUtcNow(),
        };

        db.Users.Add(user);
        await db.SaveChangesAsync(ct);

        await mail.SendConfirmationAsync(
            user.Email,
            user.DisplayName,
            tokens.IssueEmailConfirmation(user.Email),
            ct);

        return Accepted(new { status = "confirmationSent" });
    }

    [HttpPost("confirm-email")]
    [AllowAnonymous]
    public async Task<IActionResult> ConfirmEmail(CodeRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (tokens.ReadEmailConfirmation(request.Code) is not { } email)
        {
            return BadRequest(new { reason = InvalidToken });
        }

        if (await db.Users.FirstOrDefaultAsync(u => u.Email == email, ct) is not { } user)
        {
            return BadRequest(new { reason = InvalidToken });
        }

        // Confirming twice is not an error: the link is in a mailbox and may be clicked again.
        user.EmailConfirmedUtc ??= time.GetUtcNow();

        await db.SaveChangesAsync(ct);

        return NoContent();
    }

    [HttpPost("resend-confirmation")]
    [AllowAnonymous]
    public async Task<IActionResult> ResendConfirmation(EmailRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        var email = SignInService.Normalize(request.Email);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);

        if (user is { EmailConfirmedUtc: null })
        {
            await mail.SendConfirmationAsync(
                user.Email,
                user.DisplayName,
                tokens.IssueEmailConfirmation(user.Email),
                ct);
        }

        // Always 202, whether or not the address exists. Anything else turns this endpoint into a
        // way to enumerate accounts.
        return Accepted();
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ForgotPassword(EmailRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        var email = SignInService.Normalize(request.Email);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);

        if (user is { EmailConfirmedUtc: not null })
        {
            await mail.SendPasswordResetAsync(
                user.Email,
                user.DisplayName,
                tokens.IssuePasswordReset(user.Email, user.PasswordHash),
                ct);
        }

        return Accepted();
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!string.Equals(request.Password, request.ConfirmPassword, StringComparison.Ordinal))
        {
            ModelState.AddModelError(nameof(request.ConfirmPassword), "The passwords do not match.");

            return ValidationProblem(ModelState);
        }

        // The token names its own subject, so the link does not have to carry the address.
        if (tokens.ReadPasswordReset(request.Code) is not { } reset)
        {
            return BadRequest(new { reason = InvalidToken });
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == reset.Email, ct);

        // Checked against the hash it was issued for, so a link already used fails here exactly as
        // an expired one does — single use, with nothing stored to make it so.
        if (user is null || !AccountTokens.MatchesCurrentPassword(reset, user.PasswordHash))
        {
            return BadRequest(new { reason = InvalidToken });
        }

        user.PasswordHash = passwords.Hash(request.Password);
        user.SecurityStamp = NewStamp();
        user.FailedLoginCount = 0;
        user.LockoutEndUtc = null;

        // Resetting a password confirms the address: the link only reached a mailbox that owns it.
        user.EmailConfirmedUtc ??= time.GetUtcNow();

        await db.SaveChangesAsync(ct);

        // Whoever knew the old password is signed out everywhere, which is the point of a reset.
        await sessions.EndAllAsync(user, "Password reset.", ct);

        return NoContent();
    }

    private static string NewStamp() => Guid.NewGuid().ToString("N");

    /// <summary>One reason for every bad token, so a caller learns nothing from which it was.</summary>
    private const string InvalidToken = "invalidToken";

    private static MeView Describe(User user) =>
        new(true, user.Id, user.Email, user.DisplayName, user.EmailConfirmedUtc is not null);
}

/// <param name="DisplayName">What the header shows. The address is the fallback, not the label.</param>
public sealed record MeView(
    bool SignedIn,
    int? Id,
    string? Email,
    string? DisplayName,
    bool EmailConfirmed);

// ⚠ The attributes sit on the constructor parameters, not on [property:]. MVC throws rather than
// ignoring validation metadata that a record moved onto its properties.
public sealed record RegisterRequest(
    [Required][EmailAddress] string Email,
    [Required][StringLength(64, MinimumLength = 2)] string DisplayName,
    [Required][StringLength(256, MinimumLength = 12)] string Password,
    [Required] string ConfirmPassword,
    string? CaptchaToken);

public sealed record CodeRequest([Required] string Code);

public sealed record EmailRequest([Required][EmailAddress] string Email);

public sealed record ResetPasswordRequest(
    [Required] string Code,
    [Required][StringLength(256, MinimumLength = 12)] string Password,
    [Required] string ConfirmPassword);

public sealed record LoginRequest(
    [Required][EmailAddress] string Email,
    [Required] string Password,
    bool RememberMe);
