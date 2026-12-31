using System.Net;
using FortyLife.Api.Configuration;
using Microsoft.Extensions.Options;
using Pluperfect.Mail;

namespace FortyLife.Api.Mail;

/// <summary>
/// The contact form's message. Composed here rather than from a template file, matching
/// <see cref="Auth.AccountMail"/>; Forty Life keeps no mail templates on disk.
/// </summary>
public sealed class ContactMail(
    IMailer mailer,
    IOptions<MailSettings> mail,
    IOptions<ContactSettings> contact)
{
    public Task SendAsync(string name, string email, string subject, string message, CancellationToken ct)
    {
        var settings = contact.Value;

        // ⚠ Every substitution is encoded. All four values are typed by a stranger, and the display
        // name on the old site's activation mail went in raw.
        var safeName = WebUtility.HtmlEncode(name);
        var safeEmail = WebUtility.HtmlEncode(email);
        var safeSubject = WebUtility.HtmlEncode(subject);

        return mailer.SendAsync(
            new MailRequest
            {
                From = new MailAddress(mail.Value.From, mail.Value.FromDisplayName),
                To = new MailAddress(settings.Recipient),
                Bcc = string.IsNullOrWhiteSpace(settings.Bcc) ? null : new MailAddress(settings.Bcc),

                // ⚠ From stays a mailbox this domain can authenticate as, so the visitor goes on
                // Reply-To. Putting their address in From fails DMARC.
                ReplyTo = new MailAddress(email, name),
                Subject = $"Forty Life contact: {subject}",
                HtmlBody = $"""
                    <p><strong>From:</strong> {safeName} &lt;{safeEmail}&gt;</p>
                    <p><strong>Subject:</strong> {safeSubject}</p>
                    <hr />
                    {Paragraphs(message)}
                    """,
                TextBody = $"""
                    From: {name} <{email}>
                    Subject: {subject}

                    {message}
                    """,
            },
            ct);
    }

    /// <summary>The message's own line breaks as paragraphs, with the text encoded.</summary>
    private static string Paragraphs(string message) =>
        string.Concat(
            message
                .ReplaceLineEndings("\n")
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(line => $"<p>{WebUtility.HtmlEncode(line)}</p>"));
}
