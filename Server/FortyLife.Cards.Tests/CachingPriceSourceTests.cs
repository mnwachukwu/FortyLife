using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Shouldly;

namespace FortyLife.Cards.Tests;

public sealed class CachingPriceSourceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.CurrentContext.CancellationToken;

    [Test]
    public async Task A_second_ask_spares_TcgPlayer()
    {
        var (source, upstream, _) = Build();

        await source.GetPricesAsync([1042], Ct);
        var second = await source.GetPricesAsync([1042], Ct);

        upstream.Calls.ShouldBe(1);
        second.Prices.Single().TcgPlayerId.ShouldBe(1042);
    }

    [Test]
    public async Task Asks_only_for_the_ids_it_does_not_hold()
    {
        var (source, upstream, _) = Build();

        await source.GetPricesAsync([1, 2], Ct);
        await source.GetPricesAsync([2, 3], Ct);

        upstream.Asked[0].ShouldBe([1, 2]);
        upstream.Asked[1].ShouldBe([3]);
    }

    [Test]
    public async Task Returns_everything_asked_for_across_a_partial_hit()
    {
        var (source, _, _) = Build();

        await source.GetPricesAsync([1], Ct);
        var mixed = await source.GetPricesAsync([1, 2], Ct);

        mixed.Prices.Select(p => p.TcgPlayerId).Order().ShouldBe([1, 2]);
    }

    [Test]
    public async Task Asks_again_once_a_price_is_stale()
    {
        var (source, upstream, clock) = Build();

        await source.GetPricesAsync([1042], Ct);
        clock.Advance(TimeSpan.FromHours(7));
        await source.GetPricesAsync([1042], Ct);

        upstream.Calls.ShouldBe(2);
    }

    [Test]
    public async Task Holds_a_price_until_it_is_stale()
    {
        var (source, upstream, clock) = Build();

        await source.GetPricesAsync([1042], Ct);
        clock.Advance(TimeSpan.FromHours(5));
        await source.GetPricesAsync([1042], Ct);

        upstream.Calls.ShouldBe(1);
    }

    [Test]
    public async Task Remembers_that_a_product_has_no_price_and_stops_asking()
    {
        var upstream = new CountingPrices { Unpriced = true };
        var source = Source(upstream, out _);

        var first = await source.GetPricesAsync([77], Ct);
        var second = await source.GetPricesAsync([77], Ct);

        first.Unpriced.ShouldBe([77]);
        second.Unpriced.ShouldBe([77]);
        upstream.Calls.ShouldBe(1);
    }

    [Test]
    public async Task Collapses_a_repeated_id_in_one_request()
    {
        var (source, upstream, _) = Build();

        await source.GetPricesAsync([5, 5, 5], Ct);

        upstream.Asked[0].ShouldBe([5]);
    }

    [Test]
    public async Task Lets_a_refusal_through_rather_than_caching_it()
    {
        var upstream = new CountingPrices { Throw = true };
        var source = Source(upstream, out _);

        await Should.ThrowAsync<TcgPlayerException>(() => source.GetPricesAsync([1], Ct));

        upstream.Throw = false;
        var after = await source.GetPricesAsync([1], Ct);

        after.Prices.Count.ShouldBe(1);
    }

    private static (CachingPriceSource Source, CountingPrices Upstream, FakeTimeProvider Clock) Build()
    {
        var upstream = new CountingPrices();
        var source = Source(upstream, out var clock);

        return (source, upstream, clock);
    }

    private static CachingPriceSource Source(CountingPrices upstream, out FakeTimeProvider clock)
    {
        clock = new FakeTimeProvider(Now);

        return new CachingPriceSource(
            upstream,
            new MemoryCache(new MemoryCacheOptions { SizeLimit = 100 }),
            Options.Create(new TcgPlayerOptions()),
            clock);
    }

    private sealed class CountingPrices : IPriceSource
    {
        public int Calls { get; private set; }

        public List<int[]> Asked { get; } = [];

        public bool Unpriced { get; init; }

        public bool Throw { get; set; }

        public Task<PriceLookup> GetPricesAsync(IReadOnlyList<int> tcgPlayerIds, CancellationToken ct)
        {
            if (Throw)
            {
                throw new TcgPlayerException("upstream is down");
            }

            Calls++;
            Asked.Add([.. tcgPlayerIds]);

            return Task.FromResult(Unpriced
                ? new PriceLookup([], [.. tcgPlayerIds])
                : new PriceLookup(
                    [.. tcgPlayerIds.Select(id => new CardPrice(id, "Normal", 1m, 2m, 3m, 2.5m, null))],
                    []));
        }
    }
}
