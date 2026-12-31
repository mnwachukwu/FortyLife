using System.Text.Json.Serialization;

namespace FortyLife.Cards;

/// <summary>One price line for a printing. TCGplayer reports Normal and Foil separately.</summary>
public sealed record CardPrice(
    int TcgPlayerId,
    string SubType,
    decimal? Low,
    decimal? Mid,
    decimal? High,
    decimal? Market,
    decimal? DirectLow);

/// <param name="Unpriced">Product ids TCGplayer returned no price for.</param>
public sealed record PriceLookup(IReadOnlyList<CardPrice> Prices, IReadOnlyList<int> Unpriced);

/// <summary>Where prices come from.</summary>
public interface IPriceSource
{
    /// <summary>Any number of product ids: an implementation batches them itself.</summary>
    Task<PriceLookup> GetPricesAsync(IReadOnlyList<int> tcgPlayerIds, CancellationToken ct);
}

/// <summary>TCGplayer refused, or could not be reached.</summary>
public sealed class TcgPlayerException : Exception
{
    public TcgPlayerException()
    {
    }

    public TcgPlayerException(string message)
        : base(message)
    {
    }

    public TcgPlayerException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }

    public System.Net.HttpStatusCode? Status { get; init; }

    /// <summary>True when no keys are set, which is a configuration answer rather than a failure.</summary>
    public bool NotConfigured { get; init; }
}

internal sealed record TcgPlayerToken
{
    [JsonPropertyName("access_token")]
    public string AccessToken { get; init; } = "";

    [JsonPropertyName("token_type")]
    public string TokenType { get; init; } = "";

    /// <summary>
    /// Seconds. Used in place of the response's <c>.expires</c>, whose leading dot and
    /// non-ISO format make it the harder of the two to read correctly.
    /// </summary>
    [JsonPropertyName("expires_in")]
    public long ExpiresIn { get; init; }
}

internal sealed record TcgPlayerPriceResult
{
    public bool Success { get; init; }

    public IReadOnlyList<string>? Errors { get; init; }

    public IReadOnlyList<TcgPlayerPrice>? Results { get; init; }
}

internal sealed record TcgPlayerPrice
{
    public int ProductId { get; init; }

    public string? SubTypeName { get; init; }

    public decimal? LowPrice { get; init; }

    public decimal? MidPrice { get; init; }

    public decimal? HighPrice { get; init; }

    public decimal? MarketPrice { get; init; }

    public decimal? DirectLowPrice { get; init; }
}
