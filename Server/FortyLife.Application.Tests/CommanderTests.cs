using FortyLife.Application;
using Shouldly;

namespace FortyLife.Application.Tests;

public sealed class CommanderTests
{
    private static CommanderFacts Card(string name, string typeLine, string oracle = "") =>
        new(name, typeLine, oracle);

    private static readonly CommanderFacts Atraxa =
        Card("Atraxa, Praetors' Voice", "Legendary Creature — Phyrexian Angel Horror", "Flying, vigilance");

    [Test]
    public void A_legendary_creature_may_command()
    {
        // The reason this is a test: precedence made the old condition demand "can be your
        // commander" of a legendary creature as well, so ordinary commanders failed.
        Commanders.MayCommand(Atraxa).ShouldBeTrue();
        Commanders.Check([Atraxa]).ShouldBeEmpty();
    }

    [Test]
    public void A_planeswalker_that_says_so_may_command()
    {
        var teferi = Card(
            "Teferi, Temporal Archmage",
            "Legendary Planeswalker — Teferi",
            "Teferi, Temporal Archmage can be your commander.");

        Commanders.MayCommand(teferi).ShouldBeTrue();
    }

    [Test]
    public void An_ordinary_creature_may_not()
    {
        var bear = Card("Grizzly Bears", "Creature — Bear");

        Commanders.MayCommand(bear).ShouldBeFalse();
        Commanders.Check([bear]).ShouldHaveSingleItem().CardName.ShouldBe("Grizzly Bears");
    }

    [Test]
    public void A_single_illegal_commander_is_caught()
    {
        // The old rules only ran when there was more than one, so this passed.
        Commanders.Check([Card("Sol Ring", "Artifact")]).ShouldNotBeEmpty();
    }

    [Test]
    public void Two_commanders_need_a_pairing_ability()
    {
        var pair = new[]
        {
            Card("Tana, the Bloodsower", "Legendary Creature — Human Warrior", "Partner"),
            Card("Tymna the Weaver", "Legendary Creature — Human Cleric", "Partner"),
        };

        Commanders.Check(pair).ShouldBeEmpty();
    }

    [Test]
    public void Two_commanders_without_one_are_refused()
    {
        var pair = new[] { Atraxa, Card("Niv-Mizzet, Parun", "Legendary Creature — Dragon Wizard") };

        Commanders.Check(pair).Count.ShouldBe(2);
    }

    [TestCase("Friends forever")]
    [TestCase("Choose a Background")]
    [TestCase("Doctor's companion")]
    public void Every_pairing_ability_counts(string ability)
    {
        var pair = new[]
        {
            Card("One", "Legendary Creature — Human", ability),
            Card("Two", "Legendary Creature — Human", ability),
        };

        Commanders.Check(pair).ShouldBeEmpty();
    }

    [Test]
    public void Three_commanders_are_refused_however_able()
    {
        var three = Enumerable.Range(1, 3)
            .Select(i => Card($"Partner {i}", "Legendary Creature — Human", "Partner"))
            .ToList();

        Commanders.Check(three).ShouldContain(v => v.Reason.Contains("at most two"));
    }

    [Test]
    public void No_commander_at_all_is_not_a_violation()
    {
        // A collection has no command zone, and a deck being built does not yet either.
        Commanders.Check([]).ShouldBeEmpty();
    }
}
