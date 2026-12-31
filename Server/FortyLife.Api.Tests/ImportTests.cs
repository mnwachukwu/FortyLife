using System.Net;
using System.Net.Http.Json;
using FortyLife.Application;
using FortyLife.TestSupport;
using Shouldly;

namespace FortyLife.Api.Tests;

/// <summary>
/// The card-list import, over <see cref="FakeCardSource"/> rather than Scryfall. The subject is the
/// disambiguation of a bare leading count, which needs a card source to settle and so cannot be
/// tested in <c>FortyLife.Application.Tests</c> beside the parser itself.
/// </summary>
public sealed class ImportTests
{
    private FortyLifeApiFactory _api = null!;
    private HttpClient _owner = null!;

    private static CancellationToken Ct => TestContext.CurrentContext.CancellationToken;

    [SetUp]
    public async Task SetUp()
    {
        _api = new FortyLifeApiFactory();
        _owner = _api.NewBrowser();

        await _api.AddUserAsync(email: "owner@example.com");
        await SignIn();
    }

    [TearDown]
    public void TearDown()
    {
        _owner.Dispose();
        _api.Dispose();
    }

    [Test]
    public async Task A_bare_count_is_a_count_when_the_whole_line_is_not_a_card()
    {
        // What MTG Arena and MTGO deck exports write.
        _api.Cards.With("Lightning Bolt");

        var result = await Import("4 Lightning Bolt");

        result.Errors.ShouldBeEmpty();
        result.Unresolved.ShouldBeEmpty();

        var card = result.Resolved.ShouldHaveSingleItem();

        card.Name.ShouldBe("Lightning Bolt");
        card.Count.ShouldBe(4);
    }

    [Test]
    public async Task A_bare_count_is_part_of_the_name_when_the_whole_line_is_a_card()
    {
        // 🔴 The case the whole mechanism exists for. Reading 1996 as a count would ask for 1996
        // copies of "World Champion", which is not a card at all.
        _api.Cards.With("1996 World Champion");

        var result = await Import("1996 World Champion");

        result.Errors.ShouldBeEmpty();
        result.Unresolved.ShouldBeEmpty();

        var card = result.Resolved.ShouldHaveSingleItem();

        card.Name.ShouldBe("1996 World Champion");
        card.Count.ShouldBe(1);
    }

    [Test]
    public async Task The_whole_name_wins_when_both_readings_are_real_cards()
    {
        // No pair in Magic does this today — "World Champion" alone is not a card, measured against
        // Scryfall 31 Dec 2026 — so the tie is settled here rather than discovered later.
        _api.Cards.With("1996 World Champion").With("World Champion");

        var result = await Import("1996 World Champion");

        var card = result.Resolved.ShouldHaveSingleItem();

        card.Name.ShouldBe("1996 World Champion");
        card.Count.ShouldBe(1);
    }

    [Test]
    public async Task Both_readings_of_an_ambiguous_line_are_asked_in_one_batch()
    {
        // ⚠ One round trip, not two: resolving the ambiguity must not cost a request per line.
        _api.Cards.With("Lightning Bolt");

        await Import("4 Lightning Bolt");

        _api.Cards.Asked.Select(identifier => identifier.Name)
            .ShouldBe(["Lightning Bolt", "4 Lightning Bolt"], ignoreOrder: true);
    }

    [Test]
    public async Task An_unambiguous_line_asks_once()
    {
        _api.Cards.With("Island");

        await Import("4x Island");

        _api.Cards.Asked.ShouldHaveSingleItem().Name.ShouldBe("Island");
    }

    [TestCase("17-Year Cicadas")]
    [TestCase("70,000 Light-Years from Home")]
    public async Task A_name_starting_with_a_digit_that_is_not_an_integer_needs_no_disambiguation(string name)
    {
        _api.Cards.With(name);

        var result = await Import(name);

        var card = result.Resolved.ShouldHaveSingleItem();

        card.Name.ShouldBe(name);
        card.Count.ShouldBe(1);
        _api.Cards.Asked.ShouldHaveSingleItem().Name.ShouldBe(name);
    }

    [Test]
    public async Task A_line_neither_reading_resolves_is_reported_unresolved()
    {
        var result = await Import("4 Nonesuch Card");

        result.Resolved.ShouldBeEmpty();
        result.Errors.ShouldBeEmpty();

        // The count reading is what is reported back, because it is the one the user most likely meant.
        var entry = result.Unresolved.ShouldHaveSingleItem();

        entry.Name.ShouldBe("Nonesuch Card");
        entry.Count.ShouldBe(4);
    }

    [Test]
    public async Task A_bare_count_carries_its_markers_and_set_code()
    {
        _api.Cards.With("Lightning Bolt");

        var result = await Import("3 Lightning Bolt (2ed) *F*");

        var card = result.Resolved.ShouldHaveSingleItem();

        card.Name.ShouldBe("Lightning Bolt");
        card.Count.ShouldBe(3);
        card.SetCode.ShouldBe("2ed");
        card.Foil.ShouldBeTrue();
    }

    [Test]
    public async Task A_mixed_list_resolves_every_spelling_of_a_count()
    {
        _api.Cards.With("Island").With("Lightning Bolt").With("Black Lotus");

        var result = await Import("4 Island\n2x Lightning Bolt\nBlack Lotus");

        result.Errors.ShouldBeEmpty();
        result.Unresolved.ShouldBeEmpty();
        result.Resolved.Select(card => (card.Name, card.Count))
            .ShouldBe([("Island", 4), ("Lightning Bolt", 2), ("Black Lotus", 1)]);
    }

    private async Task<ImportShape> Import(string rawList)
    {
        var csrf = await _owner.GetFromJsonAsync<CsrfView>("/auth/csrf", Ct);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/collections/import");

        request.Headers.Add("X-CSRF-TOKEN", csrf!.Token);
        request.Headers.Add("Origin", FortyLifeApiFactory.Origin);
        request.Content = JsonContent.Create(new { rawList });

        using var response = await _owner.SendAsync(request, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        return (await response.Content.ReadFromJsonAsync<ImportShape>(Ct))!;
    }

    private async Task SignIn()
    {
        var csrf = await _owner.GetFromJsonAsync<CsrfView>("/auth/csrf", Ct);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/auth/login");

        request.Headers.Add("X-CSRF-TOKEN", csrf!.Token);
        request.Headers.Add("Origin", FortyLifeApiFactory.Origin);
        request.Content = JsonContent.Create(new
        {
            email = "owner@example.com",
            password = FortyLifeApiFactory.Password,
            rememberMe = false,
        });

        using var response = await _owner.SendAsync(request, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private sealed record CsrfView(string Token);

    private sealed record ImportShape(
        IReadOnlyList<ResolvedShape> Resolved,
        IReadOnlyList<CardListEntry> Unresolved,
        IReadOnlyList<CardListLineError> Errors);

    private sealed record ResolvedShape(
        string Name,
        string SetCode,
        bool Foil,
        bool IsCommander,
        int Count);
}
