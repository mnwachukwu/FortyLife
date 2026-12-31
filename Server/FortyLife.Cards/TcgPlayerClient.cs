using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FortyLife.Cards;

public sealed class TcgPlayerOptions
{
    public const string Section = "TcgPlayer";

    public string BaseAddress { get; init; } = "https://api.tcgplayer.com/";

    /// <summary>TCGplayer's own name for the public key is <c>client_id</c>.</summary>
    public string? PublicKey { get; init; }

    public string? PrivateKey { get; init; }

    /// <summary>
    /// ⚠ Conservative, not documented. TCGplayer describes the parameter only as "a comma delimited
    /// list of Ids" and states no maximum, so this is a chosen batch size rather than a published one.
    /// </summary>
    public int MaxProductsPerRequest { get; init; } = 100;

    /// <summary>Prices move daily, so they are held far more briefly than card text.</summary>
    public TimeSpan PriceTtl { get; init; } = TimeSpan.FromHours(6);

    /// <summary>A token is replaced this long before it expires.</summary>
    public TimeSpan RefreshBefore { get; init; } = TimeSpan.FromMinutes(5);

    public int RequestsPerSecond { get; init; } = 8;

    public int Burst { get; init; } = 3;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(PublicKey) && !string.IsNullOrWhiteSpace(PrivateKey);
}

/// <summary>
/// Holds the bearer token in memory and renews it before it expires. The old engine kept it in a
/// file it deleted and rewrote on every request.
/// </summary>
public sealed partial class TcgPlayerTokenProvider(
    IHttpClientFactory factory,
    IOptions<TcgPlayerOptions> options,
    TimeProvider time,
    ILogger<TcgPlayerTokenProvider> logger) : IDisposable
{
    public const string HttpClientName = "tcgplayer-token";

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly TcgPlayerOptions _options = options.Value;
    private string? _token;
    private DateTimeOffset _expires;

    public async Task<string> GetAsync(CancellationToken ct)
    {
        if (_token is not null && time.GetUtcNow() < _expires - _options.RefreshBefore)
        {
            return _token;
        }

        await _gate.WaitAsync(ct);

        try
        {
            // Another caller may have renewed it while this one waited.
            if (_token is not null && time.GetUtcNow() < _expires - _options.RefreshBefore)
            {
                return _token;
            }

            var body = new FormUrlEncodedContent(
            [
                new KeyValuePair<string, string>("grant_type", "client_credentials"),
                new KeyValuePair<string, string>("client_id", _options.PublicKey ?? ""),
                new KeyValuePair<string, string>("client_secret", _options.PrivateKey ?? ""),
            ]);

            using var http = factory.CreateClient(HttpClientName);
            using var response = await http.PostAsync("token", body, ct);

            if (!response.IsSuccessStatusCode)
            {
                // ⚠ The body of a failed token request can echo the credentials back, so only the
                // status is reported or logged.
                Refused(logger, (int)response.StatusCode);

                throw new TcgPlayerException(
                    $"TCGplayer refused the credentials with {(int)response.StatusCode}.")
                {
                    Status = response.StatusCode,
                };
            }

            var token = await response.Content.ReadFromJsonAsync<TcgPlayerToken>(ct)
                ?? throw new TcgPlayerException("TCGplayer returned an empty token response.");

            if (string.IsNullOrWhiteSpace(token.AccessToken))
            {
                throw new TcgPlayerException("TCGplayer returned a token response with no token in it.");
            }

            _token = token.AccessToken;
            _expires = time.GetUtcNow().AddSeconds(token.ExpiresIn);

            Renewed(logger, _expires);

            return _token;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose() => _gate.Dispose();

    [LoggerMessage(Level = LogLevel.Error, Message = "TCGplayer refused the credentials with {Status}.")]
    private static partial void Refused(ILogger logger, int status);

    [LoggerMessage(Level = LogLevel.Information, Message = "Renewed the TCGplayer token, good until {Expires}.")]
    private static partial void Renewed(ILogger logger, DateTimeOffset expires);
}

/// <summary>Attaches the bearer token, renewing it when needed.</summary>
internal sealed class TcgPlayerAuthHandler(TcgPlayerTokenProvider tokens) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        request.Headers.Authorization = new AuthenticationHeaderValue(
            "bearer",
            await tokens.GetAsync(cancellationToken));

        return await base.SendAsync(request, cancellationToken);
    }
}

/// <summary>
/// Prices by product id. ⚠ There is no name search here: Scryfall already reports
/// <see cref="Card.TcgPlayerId"/> for each printing.
/// </summary>
public sealed partial class TcgPlayerClient(
    HttpClient http,
    IOptions<TcgPlayerOptions> options,
    ILogger<TcgPlayerClient> logger) : IPriceSource
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    private readonly TcgPlayerOptions _options = options.Value;

    public async Task<PriceLookup> GetPricesAsync(IReadOnlyList<int> tcgPlayerIds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tcgPlayerIds);

        var wanted = tcgPlayerIds.Where(id => id > 0).Distinct().ToList();

        if (wanted.Count == 0)
        {
            return new PriceLookup([], []);
        }

        var prices = new List<CardPrice>(wanted.Count);

        foreach (var batch in wanted.Chunk(_options.MaxProductsPerRequest))
        {
            prices.AddRange(await FetchAsync(batch, ct));
        }

        var priced = prices.Select(p => p.TcgPlayerId).ToHashSet();

        return new PriceLookup(prices, wanted.Where(id => !priced.Contains(id)).ToList());
    }

    private async Task<IReadOnlyList<CardPrice>> FetchAsync(int[] batch, CancellationToken ct)
    {
        var ids = string.Join(',', batch.Select(id => id.ToString(CultureInfo.InvariantCulture)));
        var path = $"pricing/product/{ids}";

        using var response = await http.GetAsync(path, ct);

        // 404 means TCGplayer knows none of these products, which is an answer rather than a failure.
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return [];
        }

        if (!response.IsSuccessStatusCode)
        {
            var detail = await response.Content.ReadAsStringAsync(ct);
            Failed(logger, (int)response.StatusCode, detail);

            throw new TcgPlayerException(
                $"TCGplayer answered {(int)response.StatusCode} for {batch.Length} products: {detail}")
            {
                Status = response.StatusCode,
            };
        }

        var result = await response.Content.ReadFromJsonAsync<TcgPlayerPriceResult>(Json, ct);

        // 207 is a partial success: the ids it could not price are listed in errors.
        if (result?.Errors is { Count: > 0 } errors)
        {
            Partial(logger, errors);
        }

        return (result?.Results ?? [])
            .Select(p => new CardPrice(
                p.ProductId,
                p.SubTypeName ?? "Normal",
                p.LowPrice,
                p.MidPrice,
                p.HighPrice,
                p.MarketPrice,
                p.DirectLowPrice))
            .ToList();
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "TCGplayer answered {Status} for a price request: {Detail}")]
    private static partial void Failed(ILogger logger, int status, string detail);

    [LoggerMessage(Level = LogLevel.Information, Message = "TCGplayer priced some products but not others: {Errors}")]
    private static partial void Partial(ILogger logger, IReadOnlyList<string> errors);
}
