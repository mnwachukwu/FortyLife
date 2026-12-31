using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Shouldly;

namespace FortyLife.Cards.Tests;

public sealed class CachingCardSourceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.CurrentContext.CancellationToken;

    [Test]
    public async Task A_second_lookup_does_not_reach_Scryfall()
    {
        var (source, upstream, _, _) = Build();

        await source.GetByNameAsync("Island", "lea", Ct);
        await source.GetByNameAsync("Island", "lea", Ct);

        upstream.NameCalls.ShouldBe(1);
    }

    [Test]
    public async Task A_lookup_by_name_also_answers_the_later_lookup_by_id()
    {
        var (source, upstream, _, _) = Build();

        var card = await source.GetByNameAsync("Island", "lea", Ct);
        await source.GetByIdAsync(card.ScryfallId, Ct);

        upstream.IdCalls.ShouldBe(0);
    }

    [Test]
    public async Task An_expired_entry_is_fetched_again()
    {
        var (source, upstream, _, clock) = Build();

        await source.GetByNameAsync("Island", "lea", Ct);
        clock.Advance(TimeSpan.FromDays(8));
        await source.GetByNameAsync("Island", "lea", Ct);

        upstream.NameCalls.ShouldBe(2);
    }

    [Test]
    public async Task A_card_from_a_set_still_being_spoiled_goes_stale_in_minutes()
    {
        // The live path for spoilers: a set released yesterday is still moving, so a long cache
        // would show a stale card for a week.
        var (source, upstream, _, clock) = Build(releasedAt: Now.AddDays(-1));

        await source.GetByNameAsync("New Card", "nxt", Ct);
        clock.Advance(TimeSpan.FromHours(2));
        await source.GetByNameAsync("New Card", "nxt", Ct);

        upstream.NameCalls.ShouldBe(2);
    }

    [Test]
    public async Task A_card_from_an_old_set_is_held_for_days()
    {
        var (source, upstream, _, clock) = Build(releasedAt: new DateTimeOffset(1993, 8, 5, 0, 0, 0, TimeSpan.Zero));

        await source.GetByNameAsync("Island", "lea", Ct);
        clock.Advance(TimeSpan.FromDays(6));
        await source.GetByNameAsync("Island", "lea", Ct);

        upstream.NameCalls.ShouldBe(1);
    }

    [Test]
    public async Task A_batch_asks_Scryfall_only_for_what_is_not_cached()
    {
        var (source, upstream, _, _) = Build();

        await source.GetByNameAsync("Island", "lea", Ct);
        await source.GetByNameAsync("Sol Ring", "c13", Ct);
        upstream.NameCalls.ShouldBe(2);

        var (found, missing) = await source.GetManyAsync(
            [
                new CardIdentifier("Island", "lea"),
                new CardIdentifier("Sol Ring", "c13"),
                new CardIdentifier("Black Lotus", "lea"),
            ],
            Ct);

        found.Count.ShouldBe(3);
        missing.ShouldBeEmpty();

        // One upstream request, carrying the single identifier that was not already held.
        upstream.ManyCalls.ShouldBe(1);
        upstream.LastBatch.ShouldHaveSingleItem().Name.ShouldBe("Black Lotus");
    }

    [Test]
    public async Task A_batch_wholly_in_the_cache_reaches_Scryfall_not_at_all()
    {
        var (source, upstream, _, _) = Build();

        await source.GetByNameAsync("Island", "lea", Ct);

        var (found, _) = await source.GetManyAsync([new CardIdentifier("Island", "lea")], Ct);

        found.ShouldHaveSingleItem();
        upstream.ManyCalls.ShouldBe(0);
    }

    [Test]
    public async Task A_restart_still_answers_from_the_store()
    {
        var store = new FakeStore();
        var upstream = new CountingSource();
        var clock = new FakeTimeProvider(Now);

        var first = Build(upstream, store, clock);
        await first.GetByNameAsync("Island", "lea", Ct);
        upstream.NameCalls.ShouldBe(1);

        // A new memory cache, the same store: what a restarted process sees.
        var second = Build(upstream, store, clock);
        await second.GetByNameAsync("Island", "lea", Ct);

        upstream.NameCalls.ShouldBe(1);
    }

    [Test]
    public async Task A_search_is_held_briefly_and_its_cards_individually()
    {
        var (source, upstream, _, clock) = Build();

        await source.SearchAsync("island", 1, null, Ct);
        await source.SearchAsync("island", 1, null, Ct);
        upstream.SearchCalls.ShouldBe(1);

        clock.Advance(TimeSpan.FromMinutes(11));
        await source.SearchAsync("island", 1, null, Ct);
        upstream.SearchCalls.ShouldBe(2);
    }

    [Test]
    public async Task Two_sorts_of_one_query_do_not_share_a_cached_page()
    {
        // ⚠ The hazard the order is in the cache key for: without it, asking for a set by rarity
        // after asking for it by collector number is served the collector-number page.
        var (source, upstream, _, _) = Build();

        await source.SearchAsync("set:dsk", 1, "set", Ct);
        await source.SearchAsync("set:dsk", 1, "rarity", Ct);

        upstream.SearchCalls.ShouldBe(2);

        // And each is still cached under its own key.
        await source.SearchAsync("set:dsk", 1, "set", Ct);
        await source.SearchAsync("set:dsk", 1, "rarity", Ct);

        upstream.SearchCalls.ShouldBe(2);
    }

    [Test]
    public async Task An_unsorted_search_is_kept_apart_from_a_sorted_one()
    {
        var (source, upstream, _, _) = Build();

        await source.SearchAsync("set:dsk", 1, null, Ct);
        await source.SearchAsync("set:dsk", 1, "name", Ct);

        upstream.SearchCalls.ShouldBe(2);
    }

    [Test]
    public async Task A_search_result_is_stored_so_opening_one_of_its_cards_is_free()
    {
        var store = new FakeStore();
        var (source, _, _, _) = Build(store: store);

        await source.SearchAsync("island", 1, null, Ct);

        store.Saved.ShouldContain(c => c.Name == "Island");
    }

    private static CachingCardSource Build(CountingSource upstream, FakeStore store, FakeTimeProvider clock) =>
        new(upstream,
            store,
            new MemoryCache(new MemoryCacheOptions { SizeLimit = 100 }),
            Options.Create(new CardCacheOptions()),
            clock);

    private static (CachingCardSource Source, CountingSource Upstream, FakeStore Store, FakeTimeProvider Clock)
        Build(DateTimeOffset? releasedAt = null, FakeStore? store = null)
    {
        var upstream = new CountingSource
        {
            ReleasedAt = releasedAt is null
                ? new DateOnly(1993, 8, 5)
                : DateOnly.FromDateTime(releasedAt.Value.UtcDateTime),
        };
        var theStore = store ?? new FakeStore();
        var clock = new FakeTimeProvider(Now);

        return (Build(upstream, theStore, clock), upstream, theStore, clock);
    }

    private sealed class CountingSource : ICardSource
    {
        public int NameCalls { get; private set; }

        public int IdCalls { get; private set; }

        public int ManyCalls { get; private set; }

        public int SearchCalls { get; private set; }

        public IReadOnlyList<CardIdentifier> LastBatch { get; private set; } = [];

        public DateOnly? ReleasedAt { get; init; }

        public int RulingsCalls { get; private set; }

        public int PrintingsCalls { get; private set; }

        public Task<Card> GetByNameAsync(string name, string? setCode, CancellationToken ct)
        {
            NameCalls++;
            return Task.FromResult(Make(name, setCode ?? "xxx"));
        }

        public Task<IReadOnlyList<CardRuling>> GetRulingsAsync(string scryfallId, CancellationToken ct)
        {
            RulingsCalls++;
            return Task.FromResult<IReadOnlyList<CardRuling>>(
                [new CardRuling("wotc", new DateOnly(2019, 8, 23), $"A ruling for {scryfallId}.")]);
        }

        public Task<IReadOnlyList<Card>> GetPrintingsAsync(string name, CancellationToken ct)
        {
            PrintingsCalls++;
            return Task.FromResult<IReadOnlyList<Card>>([Make(name, "lea"), Make(name, "3ed")]);
        }

        public Task<Card> GetByIdAsync(string scryfallId, CancellationToken ct)
        {
            IdCalls++;
            return Task.FromResult(Make("By id", "xxx") with { ScryfallId = scryfallId });
        }

        public Task<CardPage> SearchAsync(string query, int page, string? order, CancellationToken ct)
        {
            SearchCalls++;
            return Task.FromResult(new CardPage([Make("Island", "lea")], 1, false));
        }

        public Task<(IReadOnlyList<Card> Found, IReadOnlyList<CardIdentifier> Missing)> GetManyAsync(
            IReadOnlyList<CardIdentifier> identifiers,
            CancellationToken ct)
        {
            ManyCalls++;
            LastBatch = identifiers;

            return Task.FromResult<(IReadOnlyList<Card>, IReadOnlyList<CardIdentifier>)>(
                (identifiers.Select(i => Make(i.Name, i.SetCode ?? "xxx")).ToList(), []));
        }

        public Task<IReadOnlyList<CardSet>> GetSetsAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CardSet>>([]);

        public Task<CardSet> GetSetAsync(string code, CancellationToken ct) =>
            Task.FromResult(new CardSet(code, code, "expansion", 0, ReleasedAt, null));

        private Card Make(string name, string setCode) => new(
            $"id-{name}-{setCode}".ToLowerInvariant(),
            name,
            setCode,
            setCode.ToUpperInvariant(),
            "1",
            "common",
            "",
            0,
            "Land",
            "",
            [],
            [],
            new Dictionary<string, string>(),
            [],
            null,
            null,
            ReleasedAt,
            "",
            null,
            null,
            null,
            null,
            false);
    }

    private sealed class FakeStore : ICardStore
    {
        private readonly Dictionary<string, StoredCard> _byId = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _lookups = new(StringComparer.OrdinalIgnoreCase);

        public List<Card> Saved { get; } = [];

        public DateTimeOffset SavedAt { get; set; } = Now;

        public Task<StoredCard?> GetByIdAsync(string scryfallId, CancellationToken ct) =>
            Task.FromResult(_byId.GetValueOrDefault(scryfallId));

        public Task<StoredCard?> GetByNameAsync(string name, string? setCode, CancellationToken ct) =>
            Task.FromResult(_lookups.TryGetValue($"{name}|{setCode ?? ""}", out var id)
                ? _byId.GetValueOrDefault(id)
                : null);

        public Task<IReadOnlyList<StoredCard>> GetManyAsync(
            IReadOnlyList<CardIdentifier> identifiers,
            CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<StoredCard>>(identifiers
                .Select(i => _lookups.TryGetValue($"{i.Name}|{i.SetCode ?? ""}", out var id) ? id : null)
                .Where(id => id is not null)
                .Select(id => _byId.GetValueOrDefault(id!))
                .OfType<StoredCard>()
                .ToList());

        public Task SaveAsync(IReadOnlyList<Card> cards, CancellationToken ct)
        {
            foreach (var card in cards)
            {
                Saved.Add(card);
                _byId[card.ScryfallId] = new StoredCard(card, SavedAt);
                _lookups[$"{card.Name}|{card.SetCode}"] = card.ScryfallId;
            }

            return Task.CompletedTask;
        }

        public Task SaveLookupAsync(string name, string? setCode, string scryfallId, CancellationToken ct)
        {
            _lookups[$"{name}|{setCode ?? ""}"] = scryfallId;
            return Task.CompletedTask;
        }
    }
}
