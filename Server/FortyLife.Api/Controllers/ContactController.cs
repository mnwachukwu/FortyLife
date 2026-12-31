using System.ComponentModel.DataAnnotations;
using FortyLife.Api.Auth;
using FortyLife.Api.Configuration;
using FortyLife.Api.Mail;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Pluperfect.HCaptcha;

namespace FortyLife.Api.Controllers;

/// <summary>The contact form. Routed at <c>/contact</c>: clients reach this service at api.forty.life.</summary>
[ApiController]
[Route("contact")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicies.Contact)]
public sealed partial class ContactController(
    ICaptchaVerifier captcha,
    ContactMail mail,
    IOptions<ContactSettings> contact,
    ILogger<ContactController> logger) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Submit(ContactRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!contact.Value.IsConfigured)
        {
            // Nowhere to send it. Said plainly rather than accepted and dropped.
            return Problem(
                detail: "This installation has no contact address set, so the form cannot be sent.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        // [ApiController] has already applied the annotations below and answered 400 without
        // entering this method, so every field is known good. An unreachable hCaptcha reports
        // failure rather than throwing: an unverifiable submission is not a verified one.
        if (!(await captcha.VerifyAsync(request.CaptchaToken ?? string.Empty, ct)).Success)
        {
            ModelState.AddModelError(
                nameof(ContactRequest.CaptchaToken),
                "Failed the anti-spam check. Reload the page and try again.");

            return ValidationProblem(ModelState);
        }

        try
        {
            await mail.SendAsync(request.Name, request.Email, request.Subject, request.Message, ct);
        }
        catch (Exception exception)
        {
            // Deliberately broad: a delivery failure never reaches a visitor as a stack trace.
            SendFailed(logger, exception);

            return Problem(
                detail: "Something went wrong sending your message. Try again in a moment.",
                statusCode: StatusCodes.Status502BadGateway);
        }

        return Accepted(new { status = "sent" });
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not send the contact form email.")]
    private static partial void SendFailed(ILogger logger, Exception exception);
}

public sealed record ContactRequest(
    [Required][StringLength(100, MinimumLength = 1)] string Name,
    [Required][EmailAddress] string Email,
    [Required][StringLength(150, MinimumLength = 1)] string Subject,
    [Required][StringLength(5000, MinimumLength = 1)] string Message,
    string? CaptchaToken);
