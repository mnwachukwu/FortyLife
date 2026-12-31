namespace FortyLife.Cards;

/// <summary>What Forty Life keeps about one printing. Scryfall's own shape stays internal.</summary>
public sealed record Card(
    string ScryfallId,
    string Name,
    string SetCode,
    string SetName,
    string CollectorNumber,
    string Rarity,
    string ManaCost,
    double Cmc,
    string TypeLine,
    string OracleText,
    IReadOnlyList<string> Colors,
    IReadOnlyList<string> ColorIdentity,
    IReadOnlyDictionary<string, string> Legalities,
    IReadOnlyList<CardFace> Faces,
    CardImages? Images,
    int? TcgPlayerId,
    DateOnly? ReleasedAt,
    string FlavorText,
    string? Power,
    string? Toughness,
    string? Loyalty,
    string? Artist,
    bool Reserved)
{
    public bool IsDoubleFaced => Faces.Count > 0;

    /// <summary>
    /// The bare TCGplayer product page. ⚠ Built from the id rather than Scryfall's
    /// <c>purchase_uris</c>, which is an affiliate link and falls back to a name search for a
    /// printing with no product — a search that lands on a different printing.
    /// </summary>
    public string? PurchaseUri => TcgPlayerId is > 0
        ? $"https://www.tcgplayer.com/product/{TcgPlayerId.Value}"
        : null;
}

public sealed record CardFace(
    string Name,
    string ManaCost,
    string TypeLine,
    string OracleText,
    IReadOnlyList<string> Colors,
    CardImages? Images,
    string FlavorText,
    string? Power,
    string? Toughness,
    string? Loyalty,
    string? Artist);

/// <param name="Source">Scryfall's <c>source</c>: "wotc" or "scryfall".</param>
public sealed record CardRuling(string Source, DateOnly? PublishedAt, string Comment);

public sealed record CardImages(string? Small, string? Normal, string? Large, string? ArtCrop);

public sealed record CardSet(
    string Code,
    string Name,
    string SetType,
    int CardCount,
    DateOnly? ReleasedAt,
    string? IconSvgUri);

/// <summary>One page of results, with Scryfall's own total rather than the page's length.</summary>
public sealed record CardPage(IReadOnlyList<Card> Cards, int TotalCards, bool HasMore);

/// <param name="Name">The card name. Null set code means the latest printing.</param>
public sealed record CardIdentifier(string Name, string? SetCode);
