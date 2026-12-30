namespace FortyLife.Application;

/// <param name="TypeLine">Scryfall's <c>type_line</c>.</param>
/// <param name="OracleText">Scryfall's <c>oracle_text</c>, joined across faces.</param>
public sealed record CommanderFacts(string Name, string TypeLine, string OracleText);

public sealed record CommanderViolation(string CardName, string Reason);

/// <summary>Who may lead a deck, by the Commander rules the site enforces.</summary>
public static class Commanders
{
    private const string CanBeCommander = "can be your commander";

    public static bool MayCommand(CommanderFacts card)
    {
        ArgumentNullException.ThrowIfNull(card);

        return (card.TypeLine.Contains("Legendary", StringComparison.OrdinalIgnoreCase)
                && card.TypeLine.Contains("Creature", StringComparison.OrdinalIgnoreCase))
            || card.OracleText.Contains(CanBeCommander, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether this card may share the command zone with another.</summary>
    public static bool MayPair(CommanderFacts card)
    {
        ArgumentNullException.ThrowIfNull(card);

        return card.OracleText.Contains("Partner", StringComparison.OrdinalIgnoreCase)
            || card.OracleText.Contains("Friends forever", StringComparison.OrdinalIgnoreCase)
            || card.OracleText.Contains("Choose a Background", StringComparison.OrdinalIgnoreCase)
            || card.OracleText.Contains("Doctor's companion", StringComparison.OrdinalIgnoreCase)
            || card.TypeLine.Contains("Background", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Every reason this command zone is not legal. Empty means it is.</summary>
    public static IReadOnlyList<CommanderViolation> Check(IReadOnlyList<CommanderFacts> commanders)
    {
        ArgumentNullException.ThrowIfNull(commanders);

        var violations = new List<CommanderViolation>();

        // Checked for one commander as well as for several. The old code only ran these rules when
        // there was more than one, so a single illegal commander was never caught.
        foreach (var card in commanders.Where(card => !MayCommand(card)))
        {
            violations.Add(new CommanderViolation(
                card.Name,
                "A commander has to be a legendary creature, or say \"can be your commander\"."));
        }

        if (commanders.Count > 2)
        {
            violations.Add(new CommanderViolation(
                string.Join(", ", commanders.Select(card => card.Name)),
                "A deck can have at most two commanders."));
        }
        else if (commanders.Count == 2)
        {
            foreach (var card in commanders.Where(card => !MayPair(card)))
            {
                violations.Add(new CommanderViolation(
                    card.Name,
                    "A second commander needs Partner, Friends forever, Choose a Background, or Doctor's companion."));
            }
        }

        return violations;
    }
}
