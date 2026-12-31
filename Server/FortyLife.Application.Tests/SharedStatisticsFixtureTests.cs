using System.Text.Json;
using NUnit.Framework;
using Shouldly;

namespace FortyLife.Application.Tests;

/// <summary>
/// The C# half of the shared statistics fixture.
/// </summary>
/// <remarks>
/// ⚠ The client's suite reads the same <c>fixtures/deck-statistics.json</c> and asserts the same
/// numbers. Two implementations of one piece of arithmetic drift silently otherwise, so a new case
/// goes in the fixture rather than in either suite.
/// </remarks>
[TestFixture]
public sealed class SharedStatisticsFixtureTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// ⚠ Four levels up from the test project to the repository root: the fixture is shared with the
    /// client, so it cannot live under either project.
    /// </summary>
    private static string FixturePath =>
        Path.GetFullPath(Path.Combine(
            TestContext.CurrentContext.TestDirectory,
            "..", "..", "..", "..", "..", "fixtures", "deck-statistics.json"));

    private static Fixture Load()
    {
        File.Exists(FixturePath).ShouldBeTrue($"The shared fixture is not at {FixturePath}.");

        return JsonSerializer.Deserialize<Fixture>(File.ReadAllText(FixturePath), Json)
            ?? throw new InvalidOperationException("The shared fixture did not parse.");
    }

    [Test]
    public void The_fixture_is_reachable_and_holds_cases() => Load().Cases.Count.ShouldBeGreaterThan(0);

    [Test]
    public void Every_case_in_the_shared_fixture_describes_as_it_says()
    {
        foreach (var @case in Load().Cases)
        {
            var cards = @case.Cards
                .Select(card => new DeckCardFacts(card.Count, card.Colors, card.TypeLine, card.Cmc))
                .ToList();

            var actual = DeckAnalysis.Describe(cards);
            var expected = @case.Expected;

            actual.CardCount.ShouldBe(expected.CardCount, @case.Name);
            actual.AverageCmc.ShouldBe(expected.AverageCmc, @case.Name);

            actual.Colors.White.ShouldBe(expected.Colors.White, @case.Name);
            actual.Colors.Blue.ShouldBe(expected.Colors.Blue, @case.Name);
            actual.Colors.Black.ShouldBe(expected.Colors.Black, @case.Name);
            actual.Colors.Red.ShouldBe(expected.Colors.Red, @case.Name);
            actual.Colors.Green.ShouldBe(expected.Colors.Green, @case.Name);

            actual.CardTypes.Creature.ShouldBe(expected.CardTypes.Creature, @case.Name);
            actual.CardTypes.Artifact.ShouldBe(expected.CardTypes.Artifact, @case.Name);
            actual.CardTypes.Enchantment.ShouldBe(expected.CardTypes.Enchantment, @case.Name);
            actual.CardTypes.Instant.ShouldBe(expected.CardTypes.Instant, @case.Name);
            actual.CardTypes.Sorcery.ShouldBe(expected.CardTypes.Sorcery, @case.Name);
            actual.CardTypes.Planeswalker.ShouldBe(expected.CardTypes.Planeswalker, @case.Name);
            actual.CardTypes.Land.ShouldBe(expected.CardTypes.Land, @case.Name);

            actual.Curve.Count.ShouldBe(expected.Curve.Count, @case.Name);

            for (var i = 0; i < expected.Curve.Count; i++)
            {
                actual.Curve[i].Cmc.ShouldBe(expected.Curve[i].Cmc, @case.Name);
                actual.Curve[i].Count.ShouldBe(expected.Curve[i].Count, @case.Name);
            }
        }
    }

    private sealed record Fixture(IReadOnlyList<Case> Cases);

    private sealed record Case(string Name, IReadOnlyList<FixtureCard> Cards, Expected Expected);

    private sealed record FixtureCard(int Count, IReadOnlyList<string> Colors, string TypeLine, double Cmc);

    private sealed record Expected(
        int CardCount,
        ExpectedColors Colors,
        ExpectedTypes CardTypes,
        double AverageCmc,
        IReadOnlyList<ExpectedBucket> Curve);

    private sealed record ExpectedColors(double White, double Blue, double Black, double Red, double Green);

    private sealed record ExpectedTypes(
        double Creature,
        double Artifact,
        double Enchantment,
        double Instant,
        double Sorcery,
        double Planeswalker,
        double Land);

    private sealed record ExpectedBucket(int Cmc, int Count);
}
