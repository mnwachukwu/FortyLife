namespace FortyLife.Application;

/// <param name="Colors">Scryfall's <c>colors</c>: W, U, B, R, G.</param>
public sealed record DeckCardFacts(
    int Count,
    IReadOnlyList<string> Colors,
    string TypeLine,
    double Cmc);

/// <summary>Share of the deck, 0 to 100. A card of two colors counts toward both.</summary>
public sealed record ColorShare(double White, double Blue, double Black, double Red, double Green);

public sealed record CardTypeShare(
    double Creature,
    double Artifact,
    double Enchantment,
    double Instant,
    double Sorcery,
    double Planeswalker,
    double Land);

public sealed record CmcBucket(int Cmc, int Count);

public sealed record DeckStatistics(
    int CardCount,
    ColorShare Colors,
    CardTypeShare CardTypes,
    double AverageCmc,
    IReadOnlyList<CmcBucket> Curve);

public static class DeckAnalysis
{
    private static readonly string[] TypeNames =
        ["Creature", "Artifact", "Enchantment", "Instant", "Sorcery", "Planeswalker", "Land"];

    public static DeckStatistics Describe(IReadOnlyList<DeckCardFacts> cards)
    {
        ArgumentNullException.ThrowIfNull(cards);

        var total = cards.Sum(card => card.Count);
        if (total == 0)
        {
            return new DeckStatistics(0, new ColorShare(0, 0, 0, 0, 0), Empty(), 0, []);
        }

        var colors = new ColorShare(
            ShareOfColor(cards, total, "W"),
            ShareOfColor(cards, total, "U"),
            ShareOfColor(cards, total, "B"),
            ShareOfColor(cards, total, "R"),
            ShareOfColor(cards, total, "G"));

        var types = new CardTypeShare(
            ShareOfType(cards, total, "Creature"),
            ShareOfType(cards, total, "Artifact"),
            ShareOfType(cards, total, "Enchantment"),
            ShareOfType(cards, total, "Instant"),
            ShareOfType(cards, total, "Sorcery"),
            ShareOfType(cards, total, "Planeswalker"),
            ShareOfType(cards, total, "Land"));

        // Lands are excluded: a land has no mana value, and counting zeroes drags the average toward
        // nothing and makes two decks with different spells look alike.
        var spells = cards.Where(card => !IsType(card, "Land")).ToList();
        var spellCount = spells.Sum(card => card.Count);
        var averageCmc = spellCount == 0
            ? 0
            : Math.Round(spells.Sum(card => card.Cmc * card.Count) / spellCount, 2);

        var curve = spells
            .GroupBy(card => (int)Math.Round(card.Cmc))
            .Select(group => new CmcBucket(group.Key, group.Sum(card => card.Count)))
            .OrderBy(bucket => bucket.Cmc)
            .ToList();

        return new DeckStatistics(total, colors, types, averageCmc, curve);
    }

    private static CardTypeShare Empty() => new(0, 0, 0, 0, 0, 0, 0);

    private static bool IsType(DeckCardFacts card, string type) =>
        card.TypeLine.Contains(type, StringComparison.OrdinalIgnoreCase);

    private static double ShareOfType(IReadOnlyList<DeckCardFacts> cards, int total, string type) =>
        Percent(cards.Where(card => IsType(card, type)).Sum(card => card.Count), total);

    private static double ShareOfColor(IReadOnlyList<DeckCardFacts> cards, int total, string color) =>
        Percent(
            cards.Where(card => card.Colors.Contains(color, StringComparer.OrdinalIgnoreCase))
                .Sum(card => card.Count),
            total);

    private static double Percent(int part, int total) => Math.Round(part * 100.0 / total, 2);

    /// <summary>The type names a share is reported for, in the order the client shows them.</summary>
    public static IReadOnlyList<string> ReportedTypes => TypeNames;
}
