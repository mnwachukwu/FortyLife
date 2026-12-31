using NUnit.Framework;
using Shouldly;

namespace FortyLife.Application.Tests;

[TestFixture]
public sealed class DeckLegalityTests
{
    private const int CommanderFormat = 0;
    private const int StandardFormat = 2;
    private const int VintageFormat = 5;

    private const int MainZone = 0;
    private const int SideboardZone = 1;
    private const int CommanderZone = 2;
    private const int MaybeboardZone = 3;

    private static LegalityCard Card(
        string name,
        int count = 1,
        int zone = MainZone,
        string typeLine = "Creature — Human",
        string oracle = "",
        string key = "commander",
        string? status = "legal") =>
        new(
            zone,
            name,
            typeLine,
            oracle,
            count,
            status is null
                ? new Dictionary<string, string>()
                : new Dictionary<string, string> { [key] = status });

    /// <summary>A legal hundred: one commander and 99 differently named spells.</summary>
    private static List<LegalityCard> LegalCommanderDeck()
    {
        var cards = new List<LegalityCard>
        {
            Card("Kenrith, the Returned King", zone: CommanderZone, typeLine: "Legendary Creature — Human Noble"),
        };

        for (var i = 0; i < 99; i++)
        {
            cards.Add(Card($"Spell {i}"));
        }

        return cards;
    }

    [Test]
    public void Commander_is_the_first_format()
    {
        DeckLegality.RulesFor(0).Name.ShouldBe("Commander");
        DeckLegality.AllFormats[0].Name.ShouldBe("Commander");
    }

    [Test]
    public void Frontier_keeps_the_sites_name_and_Scryfalls_key()
    {
        var frontier = DeckLegality.AllFormats.Single(format => format.Name == "Frontier");

        frontier.ScryfallKey.ShouldBe("pioneer");
    }

    [Test]
    public void A_legal_commander_deck_has_no_violations() =>
        DeckLegality.Check(CommanderFormat, LegalCommanderDeck()).ShouldBeEmpty();

    [Test]
    public void A_commander_deck_of_ninety_nine_is_refused()
    {
        var cards = LegalCommanderDeck();
        cards.RemoveAt(cards.Count - 1);

        DeckLegality.Check(CommanderFormat, cards)
            .ShouldContain(v => v.Reason.Contains("exactly 100") && v.Reason.Contains("99"));
    }

    [Test]
    public void The_commander_counts_toward_the_hundred()
    {
        // 99 in the main and one in the command zone is a legal deck, which only holds if the
        // commander is counted.
        DeckLegality.Check(CommanderFormat, LegalCommanderDeck()).ShouldBeEmpty();
    }

    [Test]
    public void A_second_copy_is_refused_in_a_singleton_format()
    {
        var cards = LegalCommanderDeck();
        cards[1] = Card("Spell 1", count: 2);
        cards.RemoveAt(cards.Count - 1);

        DeckLegality.Check(CommanderFormat, cards)
            .ShouldContain(v => v.CardName == "Spell 1" && v.Reason.Contains("singleton"));
    }

    [Test]
    public void Basic_lands_are_exempt_from_the_singleton_rule()
    {
        var cards = new List<LegalityCard>
        {
            Card("Kenrith, the Returned King", zone: CommanderZone, typeLine: "Legendary Creature — Human Noble"),
            Card("Island", count: 99, typeLine: "Basic Land — Island"),
        };

        DeckLegality.Check(CommanderFormat, cards).ShouldBeEmpty();
    }

    [Test]
    public void Copies_are_counted_across_the_main_deck_and_the_command_zone()
    {
        var cards = new List<LegalityCard>
        {
            Card("Kenrith, the Returned King", zone: CommanderZone, typeLine: "Legendary Creature — Human Noble"),
            Card("Kenrith, the Returned King", count: 1, typeLine: "Legendary Creature — Human Noble"),
            Card("Island", count: 98, typeLine: "Basic Land — Island"),
        };

        DeckLegality.Check(CommanderFormat, cards)
            .ShouldContain(v => v.CardName == "Kenrith, the Returned King" && v.Reason.Contains("singleton"));
    }

    [Test]
    public void A_banned_card_is_refused()
    {
        var cards = LegalCommanderDeck();
        cards[1] = Card("Black Lotus", status: "banned");

        DeckLegality.Check(CommanderFormat, cards)
            .ShouldContain(v => v.CardName == "Black Lotus" && v.Reason.Contains("Banned in Commander"));
    }

    [Test]
    public void A_card_not_legal_in_the_format_is_refused()
    {
        var cards = LegalCommanderDeck();
        cards[1] = Card("Shahrazad", status: "not_legal");

        DeckLegality.Check(CommanderFormat, cards)
            .ShouldContain(v => v.CardName == "Shahrazad" && v.Reason.Contains("Not legal in Commander"));
    }

    [Test]
    public void A_restricted_card_is_allowed_as_one_copy_and_refused_as_two()
    {
        var one = new List<LegalityCard>
        {
            Card("Black Lotus", count: 1, key: "vintage", status: "restricted"),
            Card("Island", count: 59, typeLine: "Basic Land — Island", key: "vintage"),
        };

        DeckLegality.Check(VintageFormat, one).ShouldBeEmpty();

        var two = new List<LegalityCard>
        {
            Card("Black Lotus", count: 2, key: "vintage", status: "restricted"),
            Card("Island", count: 58, typeLine: "Basic Land — Island", key: "vintage"),
        };

        DeckLegality.Check(VintageFormat, two)
            .ShouldContain(v => v.CardName == "Black Lotus" && v.Reason.Contains("Restricted"));
    }

    [Test]
    public void A_card_the_format_map_says_nothing_about_is_left_alone()
    {
        var cards = LegalCommanderDeck();
        cards[1] = Card("Unresolved Name", status: null);

        DeckLegality.Check(CommanderFormat, cards).ShouldBeEmpty();
    }

    [Test]
    public void A_commander_deck_with_no_commander_is_refused()
    {
        var cards = Enumerable.Range(0, 100).Select(i => Card($"Spell {i}")).ToList();

        DeckLegality.Check(CommanderFormat, cards)
            .ShouldContain(v => v.Reason.Contains("needs a commander"));
    }

    [Test]
    public void A_commander_that_is_not_a_legendary_creature_is_refused()
    {
        var cards = LegalCommanderDeck();
        cards[0] = Card("Lightning Bolt", zone: CommanderZone, typeLine: "Instant");

        DeckLegality.Check(CommanderFormat, cards)
            .ShouldContain(v => v.CardName == "Lightning Bolt" && v.Reason.Contains("legendary creature"));
    }

    [Test]
    public void Three_commanders_are_refused_even_when_all_are_Kenrith()
    {
        // ⚠ The decision, Matt 31 Dec 2026: the old code let any number through when every one was
        // named Kenrith. That exception is deliberately gone.
        var cards = new List<LegalityCard>
        {
            Card("Kenrith, the Returned King", zone: CommanderZone, typeLine: "Legendary Creature — Human Noble"),
            Card("Kenrith, the Returned King", zone: CommanderZone, typeLine: "Legendary Creature — Human Noble"),
            Card("Kenrith, the Returned King", zone: CommanderZone, typeLine: "Legendary Creature — Human Noble"),
            Card("Island", count: 97, typeLine: "Basic Land — Island"),
        };

        DeckLegality.Check(CommanderFormat, cards)
            .ShouldContain(v => v.Reason.Contains("at most two commanders"));
    }

    [Test]
    public void The_maybeboard_is_never_counted()
    {
        var cards = LegalCommanderDeck();
        cards.Add(Card("Banned Thing", count: 40, zone: MaybeboardZone, status: "banned"));

        DeckLegality.Check(CommanderFormat, cards).ShouldBeEmpty();
    }

    [Test]
    public void Standard_wants_sixty_cards_and_allows_four_copies()
    {
        var legal = new List<LegalityCard>
        {
            Card("Llanowar Elves", count: 4, key: "standard"),
            Card("Forest", count: 56, typeLine: "Basic Land — Forest", key: "standard"),
        };

        DeckLegality.Check(StandardFormat, legal).ShouldBeEmpty();

        var fifth = new List<LegalityCard>
        {
            Card("Llanowar Elves", count: 5, key: "standard"),
            Card("Forest", count: 55, typeLine: "Basic Land — Forest", key: "standard"),
        };

        DeckLegality.Check(StandardFormat, fifth)
            .ShouldContain(v => v.CardName == "Llanowar Elves" && v.Reason.Contains("allows 4 copies"));
    }

    [Test]
    public void Standard_refuses_fifty_nine_cards()
    {
        var cards = new List<LegalityCard>
        {
            Card("Forest", count: 59, typeLine: "Basic Land — Forest", key: "standard"),
        };

        DeckLegality.Check(StandardFormat, cards)
            .ShouldContain(v => v.Reason.Contains("at least 60") && v.Reason.Contains("59"));
    }

    [Test]
    public void A_sideboard_over_fifteen_is_refused()
    {
        var cards = new List<LegalityCard>
        {
            Card("Forest", count: 60, typeLine: "Basic Land — Forest", key: "standard"),
            Card("Duress", count: 16, zone: SideboardZone, key: "standard"),
        };

        DeckLegality.Check(StandardFormat, cards)
            .ShouldContain(v => v.Reason.Contains("at most 15"));
    }

    [Test]
    public void Commander_has_no_sideboard()
    {
        var cards = LegalCommanderDeck();
        cards.Add(Card("Duress", zone: SideboardZone));

        DeckLegality.Check(CommanderFormat, cards)
            .ShouldContain(v => v.Reason.Contains("no sideboard"));
    }

    [Test]
    public void A_command_zone_in_a_format_without_one_is_refused()
    {
        var cards = new List<LegalityCard>
        {
            Card("Forest", count: 60, typeLine: "Basic Land — Forest", key: "standard"),
            Card("Kenrith, the Returned King", zone: CommanderZone, typeLine: "Legendary Creature — Human Noble", key: "standard"),
        };

        DeckLegality.Check(StandardFormat, cards)
            .ShouldContain(v => v.Reason.Contains("no command zone"));
    }
}
