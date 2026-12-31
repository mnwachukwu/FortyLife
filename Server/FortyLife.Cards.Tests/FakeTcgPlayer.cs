using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace FortyLife.Cards.Tests;

/// <summary>Answers canned responses and records what was asked, so no test reaches TCGplayer.</summary>
public sealed class FakeTcgPlayer : HttpMessageHandler, IHttpClientFactory
{
    private readonly Queue<(HttpStatusCode Status, string Body)> _responses = new();

    public List<HttpRequestMessage> Requests { get; } = [];

    public List<string> Bodies { get; } = [];

    /// <summary>Price requests only, so token traffic does not have to be filtered out per test.</summary>
    public List<HttpRequestMessage> PriceRequests =>
        Requests.Where(r => r.RequestUri!.AbsolutePath.Contains("pricing", StringComparison.Ordinal)).ToList();

    public int TokenRequests =>
        Requests.Count(r => r.RequestUri!.AbsolutePath.EndsWith("token", StringComparison.Ordinal));

    public FakeTcgPlayer Returns(HttpStatusCode status, string body)
    {
        _responses.Enqueue((status, body));
        return this;
    }

    public FakeTcgPlayer ReturnsOk(string body) => Returns(HttpStatusCode.OK, body);

    public FakeTcgPlayer ReturnsToken(int expiresIn = 1209599) =>
        ReturnsOk($$"""{"access_token":"tok","token_type":"bearer","expires_in":{{expiresIn}}}""");

    public HttpClient CreateClient(string name) =>
        new(this, disposeHandler: false) { BaseAddress = new Uri("https://api.tcgplayer.com/") };

    public TcgPlayerOptions Options { get; set; } = new()
    {
        PublicKey = "public",
        PrivateKey = "private",
    };

    public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 12, 30, 12, 0, 0, TimeSpan.Zero));

    public TcgPlayerTokenProvider Tokens() =>
        new(this, Microsoft.Extensions.Options.Options.Create(Options), Time,
            NullLogger<TcgPlayerTokenProvider>.Instance);

    public TcgPlayerClient Client()
    {
        var http = new HttpClient(new TestAuthHandler(this, Tokens()), disposeHandler: false)
        {
            BaseAddress = new Uri("https://api.tcgplayer.com/"),
        };

        return new TcgPlayerClient(http, Microsoft.Extensions.Options.Options.Create(Options),
            NullLogger<TcgPlayerClient>.Instance);
    }

    /// <summary>A client that skips auth, for tests about batching and parsing alone.</summary>
    public TcgPlayerClient BareClient() =>
        new(new HttpClient(this, disposeHandler: false) { BaseAddress = new Uri("https://api.tcgplayer.com/") },
            Microsoft.Extensions.Options.Options.Create(Options),
            NullLogger<TcgPlayerClient>.Instance);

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

    private sealed class TestAuthHandler(HttpMessageHandler inner, TcgPlayerTokenProvider tokens)
        : DelegatingHandler(inner)
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            request.Headers.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue(
                    "bearer",
                    await tokens.GetAsync(cancellationToken));

            return await base.SendAsync(request, cancellationToken);
        }
    }
}
