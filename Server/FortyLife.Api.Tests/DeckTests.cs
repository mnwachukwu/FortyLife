using System.Net;
using System.Net.Http.Json;
using FortyLife.Application;
using FortyLife.Data;
using Shouldly;

namespace FortyLife.Api.Tests;

public sealed class DeckTests
{
    private const int CommanderFormat = 0;
    private const int StandardFormat = 2;

    private const int MainZone = 0;
    private const int SideboardZone = 1;
    private const int CommanderZone = 2;
    private const int MaybeboardZone = 3;

    private FortyLifeApiFactory _api = null!;
    private HttpClient _owner = null!;
    private HttpClient _stranger = null!;

    private static CancellationToken Ct => TestContext.CurrentContext.CancellationToken;

    [SetUp]
    public async Task SetUp()
    {
        _api = new FortyLifeApiFactory();
        _owner = _api.NewBrowser();
        _stranger = _api.NewBrowser();

        await _api.AddUserAsync(email: "owner@example.com");
        await _api.AddUserAsync(email: "stranger@example.com");

        await SignIn(_owner, "owner@example.com");
        await SignIn(_stranger, "stranger@example.com");
    }

    [TearDown]
    public void TearDown()
    {
        _owner.Dispose();
        _stranger.Dispose();
        _api.Dispose();
    }

    [Test]
    public async Task A_deck_is_created_and_listed()
    {
        var created = await Create("Kenrith stuff");

        created.StatusCode.ShouldBe(HttpStatusCode.Created);

        var summary = await created.Content.ReadFromJsonAsync<Summary>(Ct);

        summary!.Name.ShouldBe("Kenrith stuff");
        summary.Format.ShouldBe(CommanderFormat);
        summary.Size.ShouldBe(0);

        var mine = await _owner.GetFromJsonAsync<Summary[]>("/decks", Ct);

        mine!.ShouldHaveSingleItem().Id.ShouldBe(summary.Id);
    }

    [Test]
    public async Task An_unknown_format_is_refused()
    {
        var response = await Post(_owner, "/decks", new { name = "Nonsense", format = 99, isPrivate = false });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task The_format_list_puts_Commander_first_and_names_Frontier()
    {
        var formats = await _owner.GetFromJsonAsync<FormatView[]>("/deck-formats", Ct);

        formats![0].Name.ShouldBe("Commander");
        formats[0].Value.ShouldBe(0);
        formats[0].HasCommander.ShouldBeTrue();
        formats[0].ExactSize.ShouldBe(100);
        formats.ShouldContain(format => format.Name == "Frontier");
    }

    [Test]
    public async Task Cards_are_saved_in_their_zones_and_read_back()
    {
        var id = await CreateId("Zoned");

        await SaveCards(id,
        [
            Card("Kenrith, the Returned King", zone: CommanderZone),
            Card("Sol Ring", zone: MainZone),
            Card("Duress", zone: SideboardZone),
            Card("Rhystic Study", zone: MaybeboardZone),
        ]);

        var view = await _owner.GetFromJsonAsync<View>($"/decks/{id}", Ct);

        view!.Cards.Count.ShouldBe(4);
        view.Cards.Single(card => card.Name == "Kenrith, the Returned King").Zone.ShouldBe(CommanderZone);
        view.Cards.Single(card => card.Name == "Duress").Zone.ShouldBe(SideboardZone);
    }

    [Test]
    public async Task The_same_card_may_sit_in_two_zones()
    {
        var id = await CreateId("Both");

        await SaveCards(id, [Card("Duress", zone: MainZone), Card("Duress", zone: SideboardZone)]);

        var view = await _owner.GetFromJsonAsync<View>($"/decks/{id}", Ct);

        view!.Cards.Count.ShouldBe(2);
        view.Cards.Select(card => card.Zone).OrderBy(zone => zone).ShouldBe([MainZone, SideboardZone]);
    }

    [Test]
    public async Task Saving_replaces_rather_than_merges()
    {
        var id = await CreateId("Replaced");

        await SaveCards(id, [Card("Sol Ring"), Card("Duress")]);
        await SaveCards(id, [Card("Sol Ring")]);

        var view = await _owner.GetFromJsonAsync<View>($"/decks/{id}", Ct);

        view!.Cards.ShouldHaveSingleItem().Name.ShouldBe("Sol Ring");
    }

    [Test]
    public async Task The_maybeboard_is_left_out_of_the_size()
    {
        var id = await CreateId("Sized");

        await SaveCards(id,
        [
            Card("Sol Ring", count: 3, zone: MainZone),
            Card("Rhystic Study", count: 40, zone: MaybeboardZone),
        ]);

        var mine = await _owner.GetFromJsonAsync<Summary[]>("/decks", Ct);

        mine!.ShouldHaveSingleItem().Size.ShouldBe(3);
    }

    [Test]
    public async Task An_unknown_zone_is_refused()
    {
        var id = await CreateId("Bad zone");

        var response = await Put(_owner, $"/decks/{id}/cards", new
        {
            cards = new[] { Card("Sol Ring", zone: 9) },
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task A_private_deck_answers_404_to_a_stranger_and_200_to_its_owner()
    {
        var id = await CreateId("Secret", isPrivate: true);

        (await _stranger.GetAsync($"/decks/{id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _owner.GetAsync($"/decks/{id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_private_decks_legality_is_hidden_from_a_stranger_too()
    {
        var id = await CreateId("Secret", isPrivate: true);

        (await _stranger.GetAsync($"/decks/{id}/legality", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task The_view_count_rises_for_a_visitor_and_not_for_the_owner()
    {
        var id = await CreateId("Watched");

        await _owner.GetAsync($"/decks/{id}", Ct);

        (await _owner.GetFromJsonAsync<View>($"/decks/{id}", Ct))!.Views.ShouldBe(0);

        await _stranger.GetAsync($"/decks/{id}", Ct);

        (await _owner.GetFromJsonAsync<View>($"/decks/{id}", Ct))!.Views.ShouldBe(1);
    }

    [Test]
    public async Task A_stranger_cannot_change_or_delete_a_deck()
    {
        var id = await CreateId("Mine");

        var updated = await Put(_stranger, $"/decks/{id}", new { name = "Theirs", format = CommanderFormat, isPrivate = false });

        updated.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var cards = await Put(_stranger, $"/decks/{id}/cards", new { cards = new[] { Card("Sol Ring") } });

        cards.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var deleted = await Delete(_stranger, $"/decks/{id}");

        deleted.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_deck_is_renamed_and_deleted()
    {
        var id = await CreateId("Before");

        var updated = await Put(_owner, $"/decks/{id}", new
        {
            name = "After",
            format = StandardFormat,
            isPrivate = true,
        });

        updated.StatusCode.ShouldBe(HttpStatusCode.OK);

        var view = await _owner.GetFromJsonAsync<View>($"/decks/{id}", Ct);

        view!.Name.ShouldBe("After");
        view.Format.ShouldBe(StandardFormat);
        view.IsPrivate.ShouldBeTrue();

        (await Delete(_owner, $"/decks/{id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _owner.GetAsync($"/decks/{id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Deleting_a_deck_takes_its_cards_with_it()
    {
        var id = await CreateId("Doomed");

        await SaveCards(id, [Card("Sol Ring")]);
        await Delete(_owner, $"/decks/{id}");

        var rows = await _api.WithDbAsync(db =>
            Task.FromResult(db.DeckCards.Count(card => card.DeckId == id)));

        rows.ShouldBe(0);
    }

    [Test]
    public async Task An_empty_commander_deck_is_told_what_it_is_missing()
    {
        var id = await CreateId("Empty");

        var legality = await _owner.GetFromJsonAsync<LegalityView>($"/decks/{id}/legality", Ct);

        legality!.IsLegal.ShouldBeFalse();
        legality.Format.ShouldBe("Commander");
        legality.Violations.ShouldContain(v => v.Reason.Contains("needs a commander"));
        legality.Violations.ShouldContain(v => v.Reason.Contains("exactly 100"));
    }

    [Test]
    public async Task Legality_answers_for_a_format_without_a_command_zone()
    {
        var id = await CreateId("Sixty", format: StandardFormat);

        var legality = await _owner.GetFromJsonAsync<LegalityView>($"/decks/{id}/legality", Ct);

        legality!.Format.ShouldBe("Standard");
        legality.Violations.ShouldContain(v => v.Reason.Contains("at least 60"));
        legality.Violations.ShouldNotContain(v => v.Reason.Contains("needs a commander"));
    }

    [Test]
    public async Task Too_many_cards_are_refused()
    {
        var id = await CreateId("Flood");

        var cards = Enumerable.Range(0, 2_001).Select(i => Card($"Card {i}")).ToArray();

        var response = await Put(_owner, $"/decks/{id}/cards", new { cards });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Signing_out_hides_the_deck_list()
    {
        using var anonymous = _api.NewBrowser();

        (await anonymous.GetAsync("/decks", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    /// <summary>
    /// ⚠ The three copies of the format list agree: <c>FortyLife.Data.DeckFormat</c>'s members,
    /// <c>FortyLife.Application.DeckLegality.AllFormats</c>'s rules, and what <c>/deck-formats</c>
    /// answers. The controller casts the stored ordinal straight into <c>RulesFor</c>, so a reorder
    /// in one and not the others silently checks a deck against the neighbouring format's rules.
    /// The client's copy is held to the same order by <c>FORMAT_LABELS</c> in components/deck.ts.
    /// </summary>
    [Test]
    public async Task Every_copy_of_the_format_list_agrees()
    {
        var names = Enum.GetValues<DeckFormat>()
            .OrderBy(format => (int)format)
            .Select(format => format.ToString())
            .ToList();

        var rules = DeckLegality.AllFormats
            .Select(format => format.Name.Replace(" ", "", StringComparison.Ordinal))
            .ToList();

        rules.ShouldBe(names);

        var served = await _owner.GetFromJsonAsync<FormatView[]>("/deck-formats", Ct);

        served.ShouldNotBeNull();
        served.Select(format => format.Value).ShouldBe(Enumerable.Range(0, names.Count));
        served.Select(format => format.Name.Replace(" ", "", StringComparison.Ordinal)).ShouldBe(names);
    }

    /// <summary>
    /// ⚠ <c>FortyLife.Data.DeckZone</c>'s values are the numbers the client sends and the API
    /// stores, so they are pinned here rather than left to the enum's declaration order.
    /// </summary>
    [Test]
    public void The_zone_values_are_the_numbers_on_the_wire()
    {
        ((int)DeckZone.Main).ShouldBe(MainZone);
        ((int)DeckZone.Sideboard).ShouldBe(SideboardZone);
        ((int)DeckZone.Commander).ShouldBe(CommanderZone);
        ((int)DeckZone.Maybeboard).ShouldBe(MaybeboardZone);
        Enum.GetValues<DeckZone>().Length.ShouldBe(4);
    }

    private static object Card(string name, int count = 1, int zone = MainZone) => new
    {
        zone,
        scryfallId = (string?)null,
        name,
        setCode = (string?)null,
        setName = (string?)null,
        foil = false,
        count,
        typeLine = (string?)null,
        cmc = 0.0,
        colors = (string?)null,
    };

    private static async Task SignIn(HttpClient client, string email)
    {
        var response = await Post(
            client,
            "/auth/login",
            new { email, password = FortyLifeApiFactory.Password, rememberMe = false });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private Task<HttpResponseMessage> Create(
        string name,
        bool isPrivate = false,
        int format = CommanderFormat) =>
        Post(_owner, "/decks", new { name, description = (string?)null, format, isPrivate });

    private async Task<int> CreateId(string name, bool isPrivate = false, int format = CommanderFormat)
    {
        var response = await Create(name, isPrivate, format);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);

        return (await response.Content.ReadFromJsonAsync<Summary>(Ct))!.Id;
    }

    private async Task SaveCards(int id, object[] cards)
    {
        var response = await Put(_owner, $"/decks/{id}/cards", new { cards });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static Task<HttpResponseMessage> Post(HttpClient client, string route, object? body) =>
        Send(client, HttpMethod.Post, route, body);

    private static Task<HttpResponseMessage> Put(HttpClient client, string route, object? body) =>
        Send(client, HttpMethod.Put, route, body);

    private static Task<HttpResponseMessage> Delete(HttpClient client, string route) =>
        Send(client, HttpMethod.Delete, route, null);

    private static async Task<HttpResponseMessage> Send(
        HttpClient client,
        HttpMethod method,
        string route,
        object? body)
    {
        var csrf = await client.GetFromJsonAsync<CsrfView>("/auth/csrf", Ct);

        using var request = new HttpRequestMessage(method, route);

        request.Headers.Add("X-CSRF-TOKEN", csrf!.Token);
        request.Headers.Add("Origin", FortyLifeApiFactory.Origin);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await client.SendAsync(request, Ct);
    }

    private sealed record CsrfView(string Token);

    private sealed record Summary(int Id, string Name, int Format, bool IsPrivate, int Size, int Views);

    private sealed record View(
        int Id,
        string Name,
        string? Description,
        int Format,
        bool IsPrivate,
        bool Mine,
        int Views,
        IReadOnlyList<CardView> Cards);

    private sealed record CardView(long Id, int Zone, string Name, int Count);

    private sealed record FormatView(int Value, string Name, int? ExactSize, bool HasCommander);

    private sealed record ViolationView(string CardName, string Reason);

    private sealed record LegalityView(bool IsLegal, string Format, IReadOnlyList<ViolationView> Violations);
}
