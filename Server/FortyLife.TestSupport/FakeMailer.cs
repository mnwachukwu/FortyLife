using System.Collections.Concurrent;
using System.Web;
using Pluperfect.Mail;

namespace FortyLife.TestSupport;

/// <summary>Keeps every message instead of sending it, so a test can read the link it carried.</summary>
public sealed class FakeMailer : IMailer
{
    private readonly ConcurrentQueue<MailRequest> _sent = new();

    public IReadOnlyList<MailRequest> Sent => [.. _sent];

    public MailRequest Last =>
        _sent.LastOrDefault() ?? throw new InvalidOperationException("No message was sent.");

    public Task SendAsync(MailRequest request, CancellationToken cancellationToken = default)
    {
        _sent.Enqueue(request);

        return Task.CompletedTask;
    }

    /// <summary>The <c>code</c> query value from the most recent message's link.</summary>
    public string LastCode()
    {
        var body = Last.TextBody ?? Last.HtmlBody;
        var start = body.IndexOf("code=", StringComparison.Ordinal);

        if (start < 0)
        {
            throw new InvalidOperationException($"No code in the message: {body}");
        }

        var value = body[(start + "code=".Length)..];
        var end = value.IndexOfAny([' ', '\r', '\n', '"', '<']);

        return HttpUtility.UrlDecode(end < 0 ? value : value[..end]);
    }
}
