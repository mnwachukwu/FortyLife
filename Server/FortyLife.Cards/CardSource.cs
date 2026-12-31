namespace FortyLife.Cards;

/// <summary>Where the API gets cards from, cached or not.</summary>
public interface ICardSource
{
    Task<Card> GetByNameAsync(string name, string? setCode, CancellationToken ct);

    Task<Card> GetByIdAsync(string scryfallId, CancellationToken ct);

    /// <param name="order">
    /// Scryfall's sort: set (collector number), name, cmc, rarity, and the rest. Null takes
    /// Scryfall's own relevance order.
    /// </param>
    Task<CardPage> SearchAsync(string query, int page, string? order, CancellationToken ct);

    /// <summary>Any number of identifiers: an implementation batches to Scryfall's limit itself.</summary>
    Task<(IReadOnlyList<Card> Found, IReadOnlyList<CardIdentifier> Missing)> GetManyAsync(
        IReadOnlyList<CardIdentifier> identifiers,
        CancellationToken ct);

    Task<IReadOnlyList<CardSet>> GetSetsAsync(CancellationToken ct);

    Task<CardSet> GetSetAsync(string code, CancellationToken ct);

    Task<IReadOnlyList<CardRuling>> GetRulingsAsync(string scryfallId, CancellationToken ct);

    Task<IReadOnlyList<Card>> GetPrintingsAsync(string name, CancellationToken ct);
}

/// <summary>Scryfall with no cache in front of it.</summary>
public sealed class ScryfallCardSource(ScryfallClient client) : ICardSource
{
    public Task<Card> GetByNameAsync(string name, string? setCode, CancellationToken ct) =>
        client.GetByNameAsync(name, setCode, ct);

    public Task<Card> GetByIdAsync(string scryfallId, CancellationToken ct) =>
        client.GetByIdAsync(scryfallId, ct);

    public Task<CardPage> SearchAsync(string query, int page, string? order, CancellationToken ct) =>
        client.SearchAsync(query, page, order, ct);

    public async Task<(IReadOnlyList<Card> Found, IReadOnlyList<CardIdentifier> Missing)> GetManyAsync(
        IReadOnlyList<CardIdentifier> identifiers,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(identifiers);

        var found = new List<Card>(identifiers.Count);
        var missing = new List<CardIdentifier>();

        foreach (var batch in identifiers.Chunk(ScryfallClient.MaxIdentifiersPerRequest))
        {
            var (cards, notFound) = await client.GetManyAsync(batch, ct);
            found.AddRange(cards);
            missing.AddRange(notFound);
        }

        return (found, missing);
    }

    public Task<IReadOnlyList<CardSet>> GetSetsAsync(CancellationToken ct) => client.GetSetsAsync(ct);

    public Task<CardSet> GetSetAsync(string code, CancellationToken ct) => client.GetSetAsync(code, ct);

    public Task<IReadOnlyList<CardRuling>> GetRulingsAsync(string scryfallId, CancellationToken ct) =>
        client.GetRulingsAsync(scryfallId, ct);

    public Task<IReadOnlyList<Card>> GetPrintingsAsync(string name, CancellationToken ct) =>
        client.GetPrintingsAsync(name, ct);
}

/// <summary>A card as it was stored, with the time it was fetched so freshness is decided in one place.</summary>
public sealed record StoredCard(Card Card, DateTimeOffset FetchedUtc);

/// <summary>
/// The cache that survives a restart. Keyed by Scryfall id, which is also how a bulk import writes.
/// </summary>
public interface ICardStore
{
    Task<StoredCard?> GetByIdAsync(string scryfallId, CancellationToken ct);

    Task<StoredCard?> GetByNameAsync(string name, string? setCode, CancellationToken ct);

    Task<IReadOnlyList<StoredCard>> GetManyAsync(
        IReadOnlyList<CardIdentifier> identifiers,
        CancellationToken ct);

    Task SaveAsync(IReadOnlyList<Card> cards, CancellationToken ct);

    /// <summary>
    /// Records which printing answered a lookup. ⚠ Separate from <see cref="SaveAsync"/> because
    /// Scryfall chooses the default printing for a set-less name itself, and that choice cannot be
    /// inferred from a printing fetched for some other set.
    /// </summary>
    Task SaveLookupAsync(string name, string? setCode, string scryfallId, CancellationToken ct);
}

/// <summary>For a configuration with no database behind it.</summary>
public sealed class NullCardStore : ICardStore
{
    public Task<StoredCard?> GetByIdAsync(string scryfallId, CancellationToken ct) =>
        Task.FromResult<StoredCard?>(null);

    public Task<StoredCard?> GetByNameAsync(string name, string? setCode, CancellationToken ct) =>
        Task.FromResult<StoredCard?>(null);

    public Task<IReadOnlyList<StoredCard>> GetManyAsync(
        IReadOnlyList<CardIdentifier> identifiers,
        CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<StoredCard>>([]);

    public Task SaveAsync(IReadOnlyList<Card> cards, CancellationToken ct) => Task.CompletedTask;

    public Task SaveLookupAsync(string name, string? setCode, string scryfallId, CancellationToken ct) =>
        Task.CompletedTask;
}
