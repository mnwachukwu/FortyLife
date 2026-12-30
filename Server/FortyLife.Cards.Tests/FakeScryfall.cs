using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;

namespace FortyLife.Cards.Tests;

/// <summary>Answers canned responses and records what was asked, so no test reaches Scryfall.</summary>
public class FakeScryfall : HttpMessageHandler
{
    private readonly Queue<(HttpStatusCode Status, string Body)> _responses = new();

    public List<HttpRequestMessage> Requests { get; } = [];

    public List<string> Bodies { get; } = [];

    public FakeScryfall Returns(HttpStatusCode status, string body)
    {
        _responses.Enqueue((status, body));
        return this;
    }

    public FakeScryfall ReturnsOk(string body) => Returns(HttpStatusCode.OK, body);

    public ScryfallClient Client()
    {
        var http = new HttpClient(this) { BaseAddress = new Uri("https://api.scryfall.com/") };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("FortyLife/1.0 (+https://forty.life)");
        http.DefaultRequestHeaders.Accept.Add(new("application/json"));

        return new ScryfallClient(http, NullLogger<ScryfallClient>.Instance);
    }

    /// <summary>A client with no default headers, to show what Scryfall would refuse.</summary>
    public ScryfallClient BareClient() =>
        new(new HttpClient(this) { BaseAddress = new Uri("https://api.scryfall.com/") },
            NullLogger<ScryfallClient>.Instance);

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        Requests.Add(request);
        Bodies.Add(request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken));

        var (status, body) = _responses.Count > 0
            ? _responses.Dequeue()
            : (HttpStatusCode.InternalServerError, "{}");

        return new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
    }
}
