using System.ComponentModel.DataAnnotations;
using FortyLife.Api.Auth;
using FortyLife.Data;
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
    IAntiforgery antiforgery) : ControllerBase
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
            return new MeView(false, null, null, false);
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

    private static MeView Describe(User user) =>
        new(true, user.Id, user.Email, user.EmailConfirmedUtc is not null);
}

public sealed record MeView(bool SignedIn, int? Id, string? Email, bool EmailConfirmed);

// ⚠ The attributes sit on the constructor parameters, not on [property:]. MVC throws rather than
// ignoring validation metadata that a record moved onto its properties.
public sealed record LoginRequest(
    [Required][EmailAddress] string Email,
    [Required] string Password,
    bool RememberMe);
