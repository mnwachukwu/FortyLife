using FortyLife.Cards;

namespace FortyLife.TestSupport;

/// <summary>
/// A card source holding a named set of cards, so the import and collection routes can be tested
/// without reaching Scryfall. Only the members those routes call do anything; the rest throw, so a
/// test that needs one fails loudly rather than silently receiving an empty answer.
/// </summary>
public sealed class FakeCardSource : ICardSource
{
    private readonly Dictionary<string, Card> _byName = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Every identifier the subject asked about, in the order it asked.</summary>
    public List<CardIdentifier> Asked { get; } = [];

    /// <summary>Adds a card by name, with whatever else a route happens to read.</summary>
    public FakeCardSource With(string name, string setCode = "lea", int? tcgPlayerId = null)
    {
        _byName[name] = new Card(
            ScryfallId: Guid.NewGuid().ToString(),
            Name: name,
            SetCode: setCode,
            SetName: setCode.ToUpperInvariant(),
            CollectorNumber: "1",
            Rarity: "rare",
            ManaCost: "{R}",
            Cmc: 1,
            TypeLine: "Instant",
            OracleText: "",
            Colors: ["R"],
            ColorIdentity: ["R"],
            Legalities: new Dictionary<string, string> { ["commander"] = "legal" },
            Faces: [],
            Images: null,
            TcgPlayerId: tcgPlayerId,
            ReleasedAt: null,
            FlavorText: "",
            Power: null,
            Toughness: null,
            Loyalty: null,
            Artist: null,
            Reserved: false);

        return this;
    }

    public Task<(IReadOnlyList<Card> Found, IReadOnlyList<CardIdentifier> Missing)> GetManyAsync(
        IReadOnlyList<CardIdentifier> identifiers,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(identifiers);

        Asked.AddRange(identifiers);

        var found = new List<Card>();
        var missing = new List<CardIdentifier>();

        foreach (var identifier in identifiers)
        {
            if (_byName.TryGetValue(identifier.Name, out var card))
            {
                // The set code is honored when one was asked for, so a line naming a printing this
                // source does not hold still resolves by name, as the real source does.
                found.Add(identifier.SetCode is null ? card : card with { SetCode = identifier.SetCode });
            }
            else
            {
                missing.Add(identifier);
            }
        }

        return Task.FromResult<(IReadOnlyList<Card>, IReadOnlyList<CardIdentifier>)>((found, missing));
    }

    public Task<Card> GetByNameAsync(string name, string? setCode, CancellationToken ct) =>
        _byName.TryGetValue(name, out var card)
            ? Task.FromResult(card)
            : throw new KeyNotFoundException($"the fake holds no card named '{name}'");

    public Task<Card> GetByIdAsync(string scryfallId, CancellationToken ct) =>
        Task.FromResult(
            _byName.Values.FirstOrDefault(card => card.ScryfallId == scryfallId)
            ?? throw new KeyNotFoundException($"No card with id {scryfallId}."));

    /// <summary>
    /// Every card whose name contains the query, case ignored. ⚠ Not Scryfall's syntax: a spec that
    /// needs `t:dragon` to mean something is asking this fake to be Scryfall, which it is not. One
    /// page holds everything, so <paramref name="page"/> and <paramref name="order"/> are ignored.
    /// </summary>
    public Task<CardPage> SearchAsync(string query, int page, string? order, CancellationToken ct)
    {
        var found = _byName.Values
            .Where(card => card.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderBy(card => card.Name, StringComparer.Ordinal)
            .ToList();

        return Task.FromResult(new CardPage(found, found.Count, HasMore: false));
    }

    public Task<IReadOnlyList<CardSet>> GetSetsAsync(CancellationToken ct) =>
        throw new NotSupportedException("no test needs the set list");

    public Task<CardSet> GetSetAsync(string code, CancellationToken ct) =>
        throw new NotSupportedException("no test needs a set");

    public Task<IReadOnlyList<CardRuling>> GetRulingsAsync(string scryfallId, CancellationToken ct) =>
        throw new NotSupportedException("no test needs rulings");

    public Task<IReadOnlyList<Card>> GetPrintingsAsync(string name, CancellationToken ct) =>
        throw new NotSupportedException("no test needs printings");
}
