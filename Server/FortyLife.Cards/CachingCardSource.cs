using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace FortyLife.Cards;

public sealed class CardCacheOptions
{
    public const string Section = "CardCache";

    /// <summary>A printing from a set released longer ago than <see cref="FreshWindow"/>.</summary>
    public TimeSpan CardTtl { get; init; } = TimeSpan.FromDays(7);

    /// <summary>A printing from a set released inside <see cref="FreshWindow"/>, or not yet released.</summary>
    public TimeSpan RecentCardTtl { get; init; } = TimeSpan.FromMinutes(30);

    /// <summary>How recently a set must have been released for its cards to count as still moving.</summary>
    public TimeSpan FreshWindow { get; init; } = TimeSpan.FromDays(21);

    /// <summary>A search's result set grows as cards are spoiled, so this stays short.</summary>
    public TimeSpan SearchTtl { get; init; } = TimeSpan.FromMinutes(10);

    public TimeSpan SetsTtl { get; init; } = TimeSpan.FromHours(24);

    /// <summary>Roughly how many cards are held in memory before the least used are dropped.</summary>
    public int MemoryCardLimit { get; init; } = 5000;
}

/// <summary>
/// Memory, then the store, then Scryfall. Freshness is decided in one place from the injected clock;
/// a memory entry's own expiry is only a backstop against entries living forever.
/// </summary>
public sealed class CachingCardSource(
    ICardSource upstream,
    ICardStore store,
    IMemoryCache memory,
    IOptions<CardCacheOptions> options,
    TimeProvider time) : ICardSource
{
    private readonly CardCacheOptions _options = options.Value;

    public async Task<Card> GetByNameAsync(string name, string? setCode, CancellationToken ct)
    {
        if (FromMemory(NameKey(name, setCode)) is { } hit)
        {
            return hit;
        }

        var stored = await store.GetByNameAsync(name, setCode, ct);
        if (stored is not null && IsFresh(stored))
        {
            return Remember(stored, name, setCode);
        }

        var card = await upstream.GetByNameAsync(name, setCode, ct);
        await store.SaveAsync([card], ct);
        await store.SaveLookupAsync(name, setCode, card.ScryfallId, ct);

        return Remember(new StoredCard(card, time.GetUtcNow()), name, setCode);
    }

    public async Task<Card> GetByIdAsync(string scryfallId, CancellationToken ct)
    {
        if (FromMemory(IdKey(scryfallId)) is { } hit)
        {
            return hit;
        }

        var stored = await store.GetByIdAsync(scryfallId, ct);
        if (stored is not null && IsFresh(stored))
        {
            return Remember(stored, null, null);
        }

        var card = await upstream.GetByIdAsync(scryfallId, ct);
        await store.SaveAsync([card], ct);

        return Remember(new StoredCard(card, time.GetUtcNow()), null, null);
    }

    public async Task<CardPage> SearchAsync(string query, int page, string? order, CancellationToken ct)
    {
        // ⚠ The order is part of the key. Without it the same query in two sorts shares one entry
        // and the second caller is served the first one's page.
        var key = $"search|{query}|{order ?? ""}|{page}";

        if (Fresh<CardPage>(key, _options.SearchTtl) is { } hit)
        {
            return hit;
        }

        var result = await upstream.SearchAsync(query, page, order, ct);

        // The page's cards are stored individually too, so opening one of them is free.
        if (result.Cards.Count > 0)
        {
            await store.SaveAsync(result.Cards, ct);
        }

        Store(key, result, _options.SearchTtl, Math.Max(1, result.Cards.Count));

        return result;
    }

    public async Task<(IReadOnlyList<Card> Found, IReadOnlyList<CardIdentifier> Missing)> GetManyAsync(
        IReadOnlyList<CardIdentifier> identifiers,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(identifiers);

        var found = new List<Card>(identifiers.Count);
        var wanted = new List<CardIdentifier>();

        foreach (var id in identifiers)
        {
            if (FromMemory(NameKey(id.Name, id.SetCode)) is { } hit)
            {
                found.Add(hit);
            }
            else
            {
                wanted.Add(id);
            }
        }

        if (wanted.Count > 0)
        {
            wanted = await FromStoreAsync(wanted, found, ct);
        }

        var missing = new List<CardIdentifier>();

        foreach (var batch in wanted.Chunk(ScryfallClient.MaxIdentifiersPerRequest))
        {
            var (cards, notFound) = await upstream.GetManyAsync(batch, ct);

            await store.SaveAsync(cards, ct);

            var askedBy = batch.ToDictionary(Key, b => b, StringComparer.OrdinalIgnoreCase);

            foreach (var card in cards)
            {
                // Scryfall normalizes a name, so the spelling asked for needs its own key.
                var asked = askedBy.GetValueOrDefault(Key(card));

                if (asked is not null)
                {
                    await store.SaveLookupAsync(asked.Name, asked.SetCode, card.ScryfallId, ct);
                }

                found.Add(Remember(new StoredCard(card, time.GetUtcNow()), asked?.Name, asked?.SetCode));
            }

            missing.AddRange(notFound);
        }

        return (found, missing);
    }

    public async Task<IReadOnlyList<CardSet>> GetSetsAsync(CancellationToken ct)
    {
        if (Fresh<IReadOnlyList<CardSet>>("sets", _options.SetsTtl) is { } hit)
        {
            return hit;
        }

        var sets = await upstream.GetSetsAsync(ct);
        Store("sets", sets, _options.SetsTtl, 1);

        return sets;
    }

    public async Task<CardSet> GetSetAsync(string code, CancellationToken ct)
    {
        var key = $"set|{code.ToUpperInvariant()}";

        if (Fresh<CardSet>(key, _options.SetsTtl) is { } hit)
        {
            return hit;
        }

        var set = await upstream.GetSetAsync(code, ct);
        Store(key, set, _options.SetsTtl, 1);

        return set;
    }

    public async Task<IReadOnlyList<CardRuling>> GetRulingsAsync(string scryfallId, CancellationToken ct)
    {
        var key = $"rulings|{scryfallId}";

        if (Fresh<IReadOnlyList<CardRuling>>(key, _options.CardTtl) is { } hit)
        {
            return hit;
        }

        var rulings = await upstream.GetRulingsAsync(scryfallId, ct);
        Store(key, rulings, _options.CardTtl, 1);

        return rulings;
    }

    public async Task<IReadOnlyList<Card>> GetPrintingsAsync(string name, CancellationToken ct)
    {
        // The sets TTL, not the cards one: this list grows when a set is released, and the printings
        // already in it do not change.
        var key = $"printings|{name.ToUpperInvariant()}";

        if (Fresh<IReadOnlyList<Card>>(key, _options.SetsTtl) is { } hit)
        {
            return hit;
        }

        var printings = await upstream.GetPrintingsAsync(name, ct);
        Store(key, printings, _options.SetsTtl, Math.Max(1, printings.Count));

        return printings;
    }

    private async Task<List<CardIdentifier>> FromStoreAsync(
        List<CardIdentifier> wanted,
        List<Card> found,
        CancellationToken ct)
    {
        var stored = await store.GetManyAsync(wanted, ct);
        var fresh = new Dictionary<string, StoredCard>(StringComparer.OrdinalIgnoreCase);

        foreach (var entry in stored.Where(IsFresh))
        {
            fresh[Key(entry.Card)] = entry;
        }

        var stillWanted = new List<CardIdentifier>();

        foreach (var id in wanted)
        {
            if (fresh.TryGetValue(Key(id), out var entry))
            {
                found.Add(Remember(entry, id.Name, id.SetCode));
            }
            else
            {
                stillWanted.Add(id);
            }
        }

        return stillWanted;
    }

    private static string IdKey(string scryfallId) => $"id|{scryfallId}";

    private static string NameKey(string name, string? setCode) =>
        $"name|{name.ToUpperInvariant()}|{setCode?.ToUpperInvariant()}";

    private static string Key(Card card) => $"{card.Name}|{card.SetCode}";

    private static string Key(CardIdentifier identifier) => $"{identifier.Name}|{identifier.SetCode}";

    /// <summary>A card from a set still being spoiled goes stale quickly; an old printing does not.</summary>
    private TimeSpan TtlFor(Card card)
    {
        if (card.ReleasedAt is null)
        {
            return _options.RecentCardTtl;
        }

        var released = card.ReleasedAt.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

        return time.GetUtcNow() - released < _options.FreshWindow
            ? _options.RecentCardTtl
            : _options.CardTtl;
    }

    private bool IsFresh(StoredCard stored) => time.GetUtcNow() - stored.FetchedUtc < TtlFor(stored.Card);

    private Card? FromMemory(string key) =>
        memory.TryGetValue<StoredCard>(key, out var stored) && stored is not null && IsFresh(stored)
            ? stored.Card
            : null;

    private T? Fresh<T>(string key, TimeSpan ttl)
        where T : class =>
        memory.TryGetValue<(T Value, DateTimeOffset FetchedUtc)>(key, out var entry)
        && entry.Value is not null
        && time.GetUtcNow() - entry.FetchedUtc < ttl
            ? entry.Value
            : null;

    private void Store<T>(string key, T value, TimeSpan ttl, int size) =>
        memory.Set(key, (value, time.GetUtcNow()), Entry(ttl, size));

    private Card Remember(StoredCard stored, string? askedName, string? askedSet)
    {
        var entry = Entry(TtlFor(stored.Card), 1);

        memory.Set(IdKey(stored.Card.ScryfallId), stored, entry);

        // This printing is the answer for its own name and set, always.
        memory.Set(NameKey(stored.Card.Name, stored.Card.SetCode), stored, entry);

        // ⚠ Only the key that was actually asked. Caching a set-specific printing under the
        // set-less key would answer "Black Lotus" with Alpha where Scryfall answers Vintage Masters.
        if (askedName is not null)
        {
            memory.Set(NameKey(askedName, askedSet), stored, entry);
        }

        return stored.Card;
    }

    /// <summary>⚠ Every write goes through here: a size-limited cache throws for an entry without one.</summary>
    private static MemoryCacheEntryOptions Entry(TimeSpan ttl, int size) => new()
    {
        AbsoluteExpirationRelativeToNow = ttl,
        Size = size,
    };
}
