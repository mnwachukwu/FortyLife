using FortyLife.Cards;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace FortyLife.Data.Tests;

public sealed class DbCardStoreTests
{
    private SqliteDatabaseHost _host = null!;

    private static CancellationToken Ct => TestContext.CurrentContext.CancellationToken;

    [SetUp]
    public async Task SetUp()
    {
        _host = new SqliteDatabaseHost();
        await _host.PrepareAsync(string.Empty, Ct);
    }

    [TearDown]
    public async Task TearDown() => await _host.DisposeAsync();

    private static Card NewCard(string id, string name, string set, int? tcgPlayerId = null) => new(
        id,
        name,
        set,
        set.ToUpperInvariant(),
        "1",
        "rare",
        "{2}{U}",
        3,
        "Creature — Fish",
        "Islandwalk",
        ["U"],
        ["U"],
        new Dictionary<string, string> { ["commander"] = "legal", ["standard"] = "not_legal" },
        [],
        new CardImages("s", "n", "l", "a"),
        tcgPlayerId,
        new DateOnly(2013, 11, 1),
        "A fish of few words.",
        "2",
        "2",
        null,
        "Rebecca Guay",
        false);

    [Test]
    public async Task Round_trips_a_card_through_the_payload()
    {
        await using (var db = _host.NewContext())
        {
            await new DbCardStore(db).SaveAsync([NewCard("id-1", "Tidal Kraken", "c13", 72177)], Ct);
        }

        await using (var read = _host.NewContext())
        {
            var stored = await new DbCardStore(read).GetByIdAsync("id-1", Ct);

            stored.ShouldNotBeNull();
            var card = stored.Card;
            card.Name.ShouldBe("Tidal Kraken");
            card.SetCode.ShouldBe("c13");
            card.ManaCost.ShouldBe("{2}{U}");
            card.Cmc.ShouldBe(3);
            card.ColorIdentity.ShouldBe(["U"]);
            card.TcgPlayerId.ShouldBe(72177);
            card.Images!.ArtCrop.ShouldBe("a");
            card.ReleasedAt.ShouldBe(new DateOnly(2013, 11, 1));

            // The underscore that a payload-wide strip would have eaten.
            card.Legalities["standard"].ShouldBe("not_legal");
        }
    }

    [Test]
    public async Task Answers_a_lookup_by_name_and_set()
    {
        await using (var db = _host.NewContext())
        {
            await new DbCardStore(db).SaveAsync([NewCard("id-1", "Tidal Kraken", "c13")], Ct);
        }

        await using (var read = _host.NewContext())
        {
            var stored = await new DbCardStore(read).GetByNameAsync("Tidal Kraken", "c13", Ct);

            stored!.Card.ScryfallId.ShouldBe("id-1");
        }
    }

    [Test]
    public async Task Does_not_answer_a_set_less_lookup_from_a_printing_fetched_for_a_set()
    {
        // ⚠ Scryfall chooses the default printing for a bare name itself, and it is often not the
        // one just fetched: Black Lotus answers as Vintage Masters, not Alpha. Guessing here is the
        // "every printing reports the same wrong price" bug in a new place.
        await using (var db = _host.NewContext())
        {
            await new DbCardStore(db).SaveAsync([NewCard("id-lea", "Black Lotus", "lea")], Ct);
        }

        await using (var read = _host.NewContext())
        {
            var stored = await new DbCardStore(read).GetByNameAsync("Black Lotus", null, Ct);

            stored.ShouldBeNull();
        }
    }

    [Test]
    public async Task Answers_a_set_less_lookup_once_one_has_been_recorded()
    {
        await using (var db = _host.NewContext())
        {
            var store = new DbCardStore(db);
            await store.SaveAsync([NewCard("id-vma", "Black Lotus", "vma")], Ct);
            await store.SaveLookupAsync("Black Lotus", null, "id-vma", Ct);
        }

        await using (var read = _host.NewContext())
        {
            var stored = await new DbCardStore(read).GetByNameAsync("Black Lotus", null, Ct);

            stored!.Card.SetCode.ShouldBe("vma");
        }
    }

    [Test]
    public async Task Refetching_updates_a_row_rather_than_adding_one()
    {
        await using (var db = _host.NewContext())
        {
            var store = new DbCardStore(db);
            await store.SaveAsync([NewCard("id-1", "Tidal Kraken", "c13", 1)], Ct);
            await store.SaveAsync([NewCard("id-1", "Tidal Kraken", "c13", 2)], Ct);
        }

        await using (var read = _host.NewContext())
        {
            (await read.CachedCards.CountAsync(Ct)).ShouldBe(1);
            (await new DbCardStore(read).GetByIdAsync("id-1", Ct))!.Card.TcgPlayerId.ShouldBe(2);
        }
    }

    [Test]
    public async Task Reads_a_batch_in_one_query_and_reports_only_what_it_holds()
    {
        await using (var db = _host.NewContext())
        {
            await new DbCardStore(db).SaveAsync(
                [NewCard("id-1", "Tidal Kraken", "c13"), NewCard("id-2", "Sol Ring", "c13")],
                Ct);
        }

        await using (var read = _host.NewContext())
        {
            var stored = await new DbCardStore(read).GetManyAsync(
                [
                    new CardIdentifier("Tidal Kraken", "c13"),
                    new CardIdentifier("Sol Ring", "c13"),
                    new CardIdentifier("Black Lotus", "lea"),
                ],
                Ct);

            stored.Select(s => s.Card.Name).OrderBy(n => n).ShouldBe(["Sol Ring", "Tidal Kraken"]);
        }
    }

    [Test]
    public async Task A_batch_does_not_match_a_name_whose_set_differs()
    {
        await using (var db = _host.NewContext())
        {
            await new DbCardStore(db).SaveAsync([NewCard("id-lea", "Black Lotus", "lea")], Ct);
        }

        await using (var read = _host.NewContext())
        {
            var stored = await new DbCardStore(read).GetManyAsync(
                [new CardIdentifier("Black Lotus", "vma")],
                Ct);

            stored.ShouldBeEmpty();
        }
    }

    [Test]
    public async Task Keeps_the_time_a_card_was_fetched()
    {
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);

        await using (var db = _host.NewContext())
        {
            await new DbCardStore(db).SaveAsync([NewCard("id-1", "Tidal Kraken", "c13")], Ct);
        }

        await using (var read = _host.NewContext())
        {
            var stored = await new DbCardStore(read).GetByIdAsync("id-1", Ct);

            stored!.FetchedUtc.ShouldBeGreaterThan(before);
            stored.FetchedUtc.Offset.ShouldBe(TimeSpan.Zero);
        }
    }
}
