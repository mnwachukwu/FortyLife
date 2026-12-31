using System.Globalization;
using System.Text;

namespace FortyLife.Application;

public enum CardListFormat
{
    FortyLife,
}

/// <param name="SetCode">Null means the latest printing.</param>
/// <param name="NameIfCountIsPartOfIt">
/// Set only when the line began with a bare number, which is genuinely ambiguous: eleven real cards
/// start with a digit. It holds the reading where that number belongs to the name, so a caller with
/// a card source can try both. Null on every unambiguous line.
/// </param>
public sealed record CardListEntry(
    int Count,
    string Name,
    string? SetCode,
    bool Foil,
    bool IsCommander,
    string? NameIfCountIsPartOfIt = null);

public sealed record CardListLineError(int Line, string Text, string Message);

public sealed record CardListParseResult(
    IReadOnlyList<CardListEntry> Entries,
    IReadOnlyList<CardListLineError> Errors);

/// <summary>
/// The list format Forty Life shows its users: <c>0x CardName (SETCODE) *F* *CMDR*</c>, one card a
/// line. This is a published contract; changing what it accepts changes what their saved lists mean.
/// </summary>
public static class CardList
{
    private const string FoilMarker = "*F*";
    private const string CommanderMarker = "*CMDR*";

    public static CardListParseResult Parse(string? raw)
    {
        var entries = new List<CardListEntry>();
        var errors = new List<CardListLineError>();

        if (string.IsNullOrWhiteSpace(raw))
        {
            return new CardListParseResult(entries, errors);
        }

        // ReplaceLineEndings first: a browser posting JSON sends \n, and splitting on
        // Environment.NewLine alone made an entire list parse as one line.
        var lines = raw.ReplaceLineEndings("\n").Split('\n');

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line.Length == 0)
            {
                continue;
            }

            var entry = ParseLine(line, out var message);
            if (entry is null)
            {
                errors.Add(new CardListLineError(i + 1, line, message!));
            }
            else
            {
                entries.Add(entry);
            }
        }

        return new CardListParseResult(entries, errors);
    }

    public static string Format(
        IEnumerable<CardListEntry> entries,
        CardListFormat format = CardListFormat.FortyLife)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var builder = new StringBuilder();

        foreach (var entry in entries)
        {
            builder.Append(entry.Count.ToString(CultureInfo.InvariantCulture)).Append("x ").Append(entry.Name);

            if (!string.IsNullOrEmpty(entry.SetCode))
            {
                builder.Append(" (").Append(entry.SetCode).Append(')');
            }

            if (entry.Foil)
            {
                builder.Append(' ').Append(FoilMarker);
            }

            if (entry.IsCommander)
            {
                builder.Append(' ').Append(CommanderMarker);
            }

            // Written as \n, not Environment.NewLine, so a list round-trips the same on every host.
            builder.Append('\n');
        }

        return builder.ToString();
    }

    private static CardListEntry? ParseLine(string line, out string? message)
    {
        message = null;

        var tokens = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var first = tokens[0];

        var count = 1;
        var consumedCount = false;
        var bareCount = false;

        // A count ends in x, X or * - people type all three.
        if (first.Length > 1 && (first[^1] is 'x' or 'X' or '*')
            && int.TryParse(first[..^1], NumberStyles.None, CultureInfo.InvariantCulture, out var parsed))
        {
            if (parsed <= 0)
            {
                message = "A count has to be one or more.";
                return null;
            }

            count = parsed;
            consumedCount = true;
        }
        // A bare number, which is what MTG Arena and MTGO deck exports write. ⚠ Ambiguous, because
        // eleven real card names begin with a digit — "1996 World Champion" and nine World
        // Championships Ads. NameIfCountIsPartOfIt below carries the other reading so the caller can
        // try both; NumberStyles.None is what keeps "70,000 Light-Years from Home" and "17-Year
        // Cicadas" out of this branch, since neither first token parses as a plain integer.
        else if (tokens.Length > 1
            && int.TryParse(first, NumberStyles.None, CultureInfo.InvariantCulture, out var bare))
        {
            if (bare <= 0)
            {
                message = "A count has to be one or more.";
                return null;
            }

            count = bare;
            consumedCount = true;
            bareCount = true;
        }

        string? setCode = null;
        var foil = false;
        var isCommander = false;
        var name = new List<string>();

        // Skipping the count by index rather than by Replace, which stripped every occurrence of the
        // token rather than the leading one.
        for (var i = consumedCount ? 1 : 0; i < tokens.Length; i++)
        {
            var token = tokens[i];

            if (token.Equals(FoilMarker, StringComparison.OrdinalIgnoreCase))
            {
                foil = true;
            }
            else if (token.Equals(CommanderMarker, StringComparison.OrdinalIgnoreCase))
            {
                isCommander = true;
            }
            else if (setCode is null && token.Length > 2 && token[0] == '(' && token[^1] == ')')
            {
                setCode = token[1..^1];
            }
            else
            {
                name.Add(token);
            }
        }

        if (name.Count == 0)
        {
            message = "No card name on this line.";
            return null;
        }

        // The ambiguous reading keeps the leading number and takes a count of one. Built from the same
        // token list, so the set code, foil, and commander markers are stripped from it too.
        var wholeName = bareCount ? $"{first} {string.Join(' ', name)}" : null;

        return new CardListEntry(count, string.Join(' ', name), setCode, foil, isCommander, wholeName);
    }
}
