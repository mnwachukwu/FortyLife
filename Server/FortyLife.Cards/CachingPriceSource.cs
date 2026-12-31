using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace FortyLife.Cards;

/// <summary>
/// Holds prices in memory only. They move daily, and a stale price is worse than a slow one, so
/// nothing here persists past a restart.
/// </summary>
public sealed class CachingPriceSource(
    IPriceSource upstream,
    IMemoryCache memory,
    IOptions<TcgPlayerOptions> options,
    TimeProvider time) : IPriceSource
{
    private readonly TcgPlayerOptions _options = options.Value;

    public async Task<PriceLookup> GetPricesAsync(IReadOnlyList<int> tcgPlayerIds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tcgPlayerIds);

        var prices = new List<CardPrice>();
        var unpriced = new List<int>();
        var wanted = new List<int>();

        foreach (var id in tcgPlayerIds.Where(id => id > 0).Distinct())
        {
            switch (Cached(id))
            {
                case { Count: > 0 } hit:
                    prices.AddRange(hit);
                    break;

                // An id known to have no price is remembered too, so it is not asked for again.
                case { Count: 0 }:
                    unpriced.Add(id);
                    break;

                default:
                    wanted.Add(id);
                    break;
            }
        }

        if (wanted.Count > 0)
        {
            var fetched = await upstream.GetPricesAsync(wanted, ct);

            foreach (var group in fetched.Prices.GroupBy(p => p.TcgPlayerId))
            {
                Remember(group.Key, group.ToList());
            }

            foreach (var id in fetched.Unpriced)
            {
                Remember(id, []);
            }

            prices.AddRange(fetched.Prices);
            unpriced.AddRange(fetched.Unpriced);
        }

        return new PriceLookup(prices, unpriced);
    }

    private IReadOnlyList<CardPrice>? Cached(int id) =>
        memory.TryGetValue<(IReadOnlyList<CardPrice> Prices, DateTimeOffset FetchedUtc)>(Key(id), out var entry)
        && entry.Prices is not null
        && time.GetUtcNow() - entry.FetchedUtc < _options.PriceTtl
            ? entry.Prices
            : null;

    private void Remember(int id, IReadOnlyList<CardPrice> prices) =>
        memory.Set(
            Key(id),
            (prices, time.GetUtcNow()),
            new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = _options.PriceTtl,
                Size = 1,
            });

    private static string Key(int id) => $"price|{id}";
}

/// <summary>Stands in when no TCGplayer keys are configured, so the API still starts.</summary>
public sealed class UnconfiguredPriceSource : IPriceSource
{
    public Task<PriceLookup> GetPricesAsync(IReadOnlyList<int> tcgPlayerIds, CancellationToken ct) =>
        throw new TcgPlayerException("Pricing is not configured: TcgPlayer:PublicKey and TcgPlayer:PrivateKey are unset.")
        {
            NotConfigured = true,
        };
}
