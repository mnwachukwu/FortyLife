using System.Net;
using FortyLife.Api.Configuration;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Pluperfect.Mail;

namespace FortyLife.Api.Auth;

/// <summary>The two messages an account needs: confirm the address, and reset the password.</summary>
public sealed class AccountMail(
    IMailer mailer,
    IOptions<MailSettings> mail,
    IOptions<SiteSettings> site)
{
    public Task SendConfirmationAsync(string email, string displayName, string token, CancellationToken ct) =>
        SendAsync(
            email,
            displayName,
            "Confirm your Forty Life address",
            "Confirm your address",
            "Welcome to Forty Life. Confirm your address to finish setting up your account.",
            "Confirm my address",
            Link("/confirm-email", token),
            "The link is good for seven days.",
            ct);

    public Task SendPasswordResetAsync(string email, string displayName, string token, CancellationToken ct) =>
        SendAsync(
            email,
            displayName,
            "Reset your Forty Life password",
            "Reset your password",
            "Someone asked to reset the password for this address. If that was not you, nothing has changed and you can ignore this message.",
            "Choose a new password",
            Link("/reset-password", token),
            "The link is good for two hours and can be used once.",
            ct);

    private string Link(string path, string token) =>
        QueryHelpers.AddQueryString(
            $"{site.Value.ClientBaseUrl.TrimEnd('/')}{path}",
            "code",
            token);

    private async Task SendAsync(
        string email,
        string displayName,
        string subject,
        string heading,
        string lead,
        string action,
        string url,
        string footer,
        CancellationToken ct)
    {
        var name = WebUtility.HtmlEncode(displayName);
        var href = WebUtility.HtmlEncode(url);

        await mailer.SendAsync(
            new MailRequest
            {
                From = new MailAddress(mail.Value.From, mail.Value.FromDisplayName),
                To = new MailAddress(email, displayName),
                Subject = subject,
                HtmlBody = $"""
                    <p>Hello {name},</p>
                    <h1>{WebUtility.HtmlEncode(heading)}</h1>
                    <p>{WebUtility.HtmlEncode(lead)}</p>
                    <p><a href="{href}">{WebUtility.HtmlEncode(action)}</a></p>
                    <p>{WebUtility.HtmlEncode(footer)}</p>
                    """,
                TextBody = $"""
                    Hello {displayName},

                    {lead}

                    {action}: {url}

                    {footer}
                    """,
            },
            ct);
    }
}
