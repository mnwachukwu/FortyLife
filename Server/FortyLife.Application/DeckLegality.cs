namespace FortyLife.Application;

/// <summary>
/// What legality needs to know about one card in a deck.
/// </summary>
/// <remarks>
/// Deliberately not <see cref="DeckCardFacts"/>, which carries what the <em>statistics</em> need —
/// colors and mana value. Legality needs the zone, the oracle text, and the format map instead, and
/// the statistics run in the browser while this runs here.
/// </remarks>
/// <param name="Zone">0 Main, 1 Sideboard, 2 Commander, 3 Maybeboard — FortyLife.Data.DeckZone.</param>
/// <param name="Legalities">Scryfall's per-format map for this card's printing.</param>
public sealed record LegalityCard(
    int Zone,
    string Name,
    string TypeLine,
    string OracleText,
    int Count,
    IReadOnlyDictionary<string, string> Legalities);

public sealed record DeckViolation(string CardName, string Reason);

/// <param name="MinimumSize">The smallest legal main deck, commanders counted where they count.</param>
/// <param name="ExactSize">Set where the deck must be exactly this size rather than at least it.</param>
/// <param name="CopyLimit">The most copies of one card, basic lands excepted.</param>
/// <param name="SideboardLimit">The largest legal sideboard. Zero means the format has none.</param>
/// <param name="ScryfallKey">The key this format takes in Scryfall's legalities map.</param>
public sealed record FormatRules(
    string Name,
    int MinimumSize,
    int? ExactSize,
    int CopyLimit,
    int SideboardLimit,
    string ScryfallKey,
    bool HasCommander);

/// <summary>Whether a deck is legal for its format.</summary>
public static class DeckLegality
{
    private const int MainZone = 0;
    private const int SideboardZone = 1;
    private const int CommanderZone = 2;
    private const int MaybeboardZone = 3;

    /// <summary>
    /// The rules per format, indexed by <c>FortyLife.Data.DeckFormat</c>'s value.
    /// </summary>
    /// <remarks>
    /// ⚠ Commander is first, matching that enum. The singleton formats are the two with
    /// <c>CopyLimit</c> 1; everything else is the usual four.
    /// </remarks>
    private static readonly FormatRules[] Rules =
    [
        new("Commander", 100, 100, 1, 0, "commander", true),
        new("Duel Commander", 100, 100, 1, 0, "duel", true),
        new("Standard", 60, null, 4, 15, "standard", false),
        new("Modern", 60, null, 4, 15, "modern", false),
        new("Legacy", 60, null, 4, 15, "legacy", false),
        new("Vintage", 60, null, 4, 15, "vintage", false),
        // Scryfall calls this pioneer; the site has always called it Frontier.
        new("Frontier", 60, null, 4, 15, "pioneer", false),
        new("Pauper", 60, null, 4, 15, "pauper", false),
        new("Penny", 60, null, 4, 15, "penny", false),
        new("Old School", 60, null, 4, 15, "oldschool", false),
        new("Future", 60, null, 4, 15, "future", false),
    ];

    public static IReadOnlyList<FormatRules> AllFormats => Rules;

    public static FormatRules RulesFor(int format) =>
        format >= 0 && format < Rules.Length
            ? Rules[format]
            : throw new ArgumentOutOfRangeException(nameof(format));

    /// <summary>Every reason this deck is not legal for the format. Empty means it is.</summary>
    public static IReadOnlyList<DeckViolation> Check(int format, IReadOnlyList<LegalityCard> cards)
    {
        ArgumentNullException.ThrowIfNull(cards);

        var rules = RulesFor(format);
        var violations = new List<DeckViolation>();

        // ⚠ The maybeboard is a scratch list and is never counted or checked. Nothing in it is part
        // of the deck.
        var counted = cards.Where(card => card.Zone != MaybeboardZone).ToList();
        var main = counted.Where(card => card.Zone == MainZone).ToList();
        var sideboard = counted.Where(card => card.Zone == SideboardZone).ToList();
        var commanders = counted.Where(card => card.Zone == CommanderZone).ToList();

        CheckSize(rules, main, commanders, sideboard, violations);
        CheckCopies(rules, main, commanders, violations);
        CheckFormatLegality(rules, counted, violations);
        CheckCommanders(rules, commanders, violations);

        return violations;
    }

    private static void CheckSize(
        FormatRules rules,
        List<LegalityCard> main,
        List<LegalityCard> commanders,
        List<LegalityCard> sideboard,
        List<DeckViolation> violations)
    {
        // A commander is part of the hundred, so it counts toward the deck's size.
        var size = Total(main) + (rules.HasCommander ? Total(commanders) : 0);

        if (rules.ExactSize is { } exact && size != exact)
        {
            violations.Add(new DeckViolation(
                "",
                $"{rules.Name} decks are exactly {exact} cards. This one has {size}."));
        }
        else if (rules.ExactSize is null && size < rules.MinimumSize)
        {
            violations.Add(new DeckViolation(
                "",
                $"{rules.Name} decks are at least {rules.MinimumSize} cards. This one has {size}."));
        }

        var side = Total(sideboard);

        if (side > rules.SideboardLimit)
        {
            violations.Add(new DeckViolation(
                "",
                rules.SideboardLimit == 0
                    ? $"{rules.Name} has no sideboard, and this one has {side} cards in it."
                    : $"A {rules.Name} sideboard holds at most {rules.SideboardLimit} cards. This one has {side}."));
        }
    }

    private static void CheckCopies(
        FormatRules rules,
        List<LegalityCard> main,
        List<LegalityCard> commanders,
        List<DeckViolation> violations)
    {
        // Copies are counted across the deck proper, so two in the main and one in the command zone
        // is three for a singleton format.
        var byName = main.Concat(commanders)
            .Where(card => !IsBasicLand(card))
            .GroupBy(card => card.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var group in byName)
        {
            var copies = Total([.. group]);

            if (copies > rules.CopyLimit)
            {
                violations.Add(new DeckViolation(
                    group.Key,
                    rules.CopyLimit == 1
                        ? $"{rules.Name} is singleton, so only one copy is allowed. This deck has {copies}."
                        : $"{rules.Name} allows {rules.CopyLimit} copies. This deck has {copies}."));
            }
        }
    }

    private static void CheckFormatLegality(
        FormatRules rules,
        List<LegalityCard> counted,
        List<DeckViolation> violations)
    {
        foreach (var card in counted)
        {
            // A card Scryfall says nothing about is left alone: silence is not a refusal, and an
            // unresolved name has no legalities at all.
            if (!card.Legalities.TryGetValue(rules.ScryfallKey, out var status))
            {
                continue;
            }

            if (status is "banned")
            {
                violations.Add(new DeckViolation(card.Name, $"Banned in {rules.Name}."));
            }
            else if (status is "not_legal")
            {
                violations.Add(new DeckViolation(card.Name, $"Not legal in {rules.Name}."));
            }
            else if (status is "restricted" && card.Count > 1)
            {
                violations.Add(new DeckViolation(
                    card.Name,
                    $"Restricted in {rules.Name}, so only one copy is allowed. This deck has {card.Count}."));
            }
        }
    }

    private static void CheckCommanders(
        FormatRules rules,
        List<LegalityCard> commanders,
        List<DeckViolation> violations)
    {
        if (!rules.HasCommander)
        {
            if (commanders.Count > 0)
            {
                violations.Add(new DeckViolation(
                    "",
                    $"{rules.Name} has no command zone, and this deck has cards in one."));
            }

            return;
        }

        if (commanders.Count == 0)
        {
            violations.Add(new DeckViolation("", $"A {rules.Name} deck needs a commander."));

            return;
        }

        // The command-zone rules themselves live in Commanders, which the card detail also uses, so
        // there is one answer to "may this card lead a deck".
        var facts = commanders
            .Select(card => new CommanderFacts(card.Name, card.TypeLine, card.OracleText))
            .ToList();

        foreach (var violation in Commanders.Check(facts))
        {
            violations.Add(new DeckViolation(violation.CardName, violation.Reason));
        }
    }

    /// <summary>A basic land is exempt from every copy limit, including a singleton format's.</summary>
    private static bool IsBasicLand(LegalityCard card) =>
        card.TypeLine.Contains("Basic", StringComparison.OrdinalIgnoreCase)
        && card.TypeLine.Contains("Land", StringComparison.OrdinalIgnoreCase);

    private static int Total(IReadOnlyList<LegalityCard> cards) => cards.Sum(card => card.Count);
}
