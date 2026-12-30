using FortyLife.Application;
using Shouldly;

namespace FortyLife.Application.Tests;

public sealed class DeckStatisticsTests
{
    private static DeckCardFacts Card(int count, string typeLine, double cmc, params string[] colors) =>
        new(count, colors, typeLine, cmc);

    [Test]
    public void An_empty_deck_describes_as_zero_rather_than_dividing_by_it()
    {
        var stats = DeckAnalysis.Describe([]);

        stats.CardCount.ShouldBe(0);
        stats.AverageCmc.ShouldBe(0);
        stats.Curve.ShouldBeEmpty();
    }

    [Test]
    public void Counts_copies_rather_than_lines()
    {
        var stats = DeckAnalysis.Describe([Card(4, "Creature — Bear", 2, "G"), Card(1, "Land", 0)]);

        stats.CardCount.ShouldBe(5);
        stats.CardTypes.Creature.ShouldBe(80);
        stats.CardTypes.Land.ShouldBe(20);
    }

    [Test]
    public void A_two_coloured_card_counts_toward_both()
    {
        var stats = DeckAnalysis.Describe([Card(1, "Creature — Dragon", 5, "U", "R")]);

        stats.Colors.Blue.ShouldBe(100);
        stats.Colors.Red.ShouldBe(100);
        stats.Colors.Green.ShouldBe(0);
    }

    [Test]
    public void Lands_are_left_out_of_the_average_mana_value()
    {
        // 36 lands at nothing would drag a Commander deck's average to about a third of the truth.
        var stats = DeckAnalysis.Describe([Card(1, "Creature — Bear", 2, "G"), Card(3, "Basic Land — Forest", 0)]);

        stats.AverageCmc.ShouldBe(2);
    }

    [Test]
    public void A_deck_of_nothing_but_lands_has_no_average_rather_than_an_error()
    {
        DeckAnalysis.Describe([Card(40, "Basic Land — Island", 0)]).AverageCmc.ShouldBe(0);
    }

    [Test]
    public void The_curve_groups_by_mana_value_and_leaves_lands_out()
    {
        var stats = DeckAnalysis.Describe(
        [
            Card(4, "Instant", 1, "R"),
            Card(2, "Creature — Bear", 2, "G"),
            Card(1, "Sorcery", 2, "U"),
            Card(10, "Basic Land — Forest", 0),
        ]);

        stats.Curve.ShouldBe([new CmcBucket(1, 4), new CmcBucket(2, 3)]);
    }

    [Test]
    public void A_card_counts_under_every_type_on_its_line()
    {
        var stats = DeckAnalysis.Describe([Card(1, "Artifact Creature — Golem", 4)]);

        stats.CardTypes.Artifact.ShouldBe(100);
        stats.CardTypes.Creature.ShouldBe(100);
    }

    [Test]
    public void Shares_are_rounded_rather_than_left_long()
    {
        var stats = DeckAnalysis.Describe([Card(1, "Creature — Bear", 2, "G"), Card(2, "Instant", 1, "R")]);

        stats.CardTypes.Creature.ShouldBe(33.33);
        stats.CardTypes.Instant.ShouldBe(66.67);
    }
}
