using System.Net;
using System.Net.Http.Json;
using FortyLife.Data;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace FortyLife.Api.Tests;

public sealed class CollectionTests
{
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
    public async Task A_collection_is_created_and_listed()
    {
        var created = await Create("Trade binder");

        created.StatusCode.ShouldBe(HttpStatusCode.Created);

        var mine = await _owner.GetFromJsonAsync<List<Summary>>("/collections", Ct);

        mine!.Count.ShouldBe(1);
        mine[0].Name.ShouldBe("Trade binder");
    }

    [Test]
    public async Task Only_my_own_collections_are_listed()
    {
        await Create("Mine");

        var theirs = await _stranger.GetFromJsonAsync<List<Summary>>("/collections", Ct);

        theirs!.ShouldBeEmpty();
    }

    [Test]
    public async Task A_public_collection_is_readable_by_anyone()
    {
        var id = await CreateId("Public binder", isPrivate: false);

        using var anonymous = _api.NewBrowser();

        (await anonymous.GetAsync(new Uri($"/collections/{id}", UriKind.Relative), Ct))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_private_collection_answers_404_to_a_stranger_rather_than_403()
    {
        // ⚠ 403 would confirm it exists, which is the thing being kept private.
        var id = await CreateId("Secret", isPrivate: true);

        var response = await _stranger.GetAsync(new Uri($"/collections/{id}", UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_private_collection_answers_404_to_a_signed_out_visitor()
    {
        var id = await CreateId("Secret", isPrivate: true);

        using var anonymous = _api.NewBrowser();

        (await anonymous.GetAsync(new Uri($"/collections/{id}", UriKind.Relative), Ct))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_private_collection_is_readable_by_its_owner()
    {
        var id = await CreateId("Secret", isPrivate: true);

        var response = await _owner.GetAsync(new Uri($"/collections/{id}", UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<View>(Ct))!.Mine.ShouldBeTrue();
    }

    [Test]
    public async Task A_collection_that_does_not_exist_answers_404()
    {
        (await _owner.GetAsync(new Uri("/collections/99999", UriKind.Relative), Ct))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_visitor_increments_the_view_count()
    {
        var id = await CreateId("Public binder", isPrivate: false);

        await _stranger.GetAsync(new Uri($"/collections/{id}", UriKind.Relative), Ct);

        var views = await _api.WithDbAsync(db =>
            db.Collections.Where(c => c.CollectionId == id).Select(c => c.Views).SingleAsync(Ct));

        views.ShouldBe(1);
    }

    [Test]
    public async Task A_visitor_is_shown_a_count_that_includes_their_own_visit()
    {
        // ⚠ ExecuteUpdateAsync does not touch the already-loaded entity, so without the increment on
        // it the first visitor is served 0 while the stored count is 1.
        var id = await CreateId("Public binder", isPrivate: false);

        var first = await _stranger.GetFromJsonAsync<Viewed>(
            new Uri($"/collections/{id}", UriKind.Relative), Ct);

        first!.Views.ShouldBe(1);

        var second = await _stranger.GetFromJsonAsync<Viewed>(
            new Uri($"/collections/{id}", UriKind.Relative), Ct);

        second!.Views.ShouldBe(2);

        var stored = await _api.WithDbAsync(db =>
            db.Collections.Where(c => c.CollectionId == id).Select(c => c.Views).SingleAsync(Ct));

        stored.ShouldBe(2);
    }

    [Test]
    public async Task The_owner_is_shown_the_true_total_rather_than_one_more()
    {
        var id = await CreateId("Public binder", isPrivate: false);

        await _stranger.GetAsync(new Uri($"/collections/{id}", UriKind.Relative), Ct);

        var mine = await _owner.GetFromJsonAsync<Viewed>(
            new Uri($"/collections/{id}", UriKind.Relative), Ct);

        mine!.Views.ShouldBe(1);
    }

    [Test]
    public async Task The_owner_does_not_inflate_their_own_view_count()
    {
        var id = await CreateId("Public binder", isPrivate: false);

        await _owner.GetAsync(new Uri($"/collections/{id}", UriKind.Relative), Ct);
        await _owner.GetAsync(new Uri($"/collections/{id}", UriKind.Relative), Ct);

        var views = await _api.WithDbAsync(db =>
            db.Collections.Where(c => c.CollectionId == id).Select(c => c.Views).SingleAsync(Ct));

        views.ShouldBe(0);
    }

    [Test]
    public async Task Saving_cards_replaces_the_list_rather_than_merging()
    {
        var id = await CreateId("Binder");

        await SaveCards(id, [Card("Lightning Bolt", 4), Card("Shivan Dragon", 1)]);
        await SaveCards(id, [Card("Black Lotus", 1)]);

        var names = await _api.WithDbAsync(db =>
            db.CollectionCards.Where(c => c.CollectionId == id).Select(c => c.Name).ToListAsync(Ct));

        names.ShouldBe(["Black Lotus"]);
    }

    [Test]
    public async Task Saving_an_empty_list_empties_the_collection()
    {
        // A merge could not express this, which is why a save is a replacement.
        var id = await CreateId("Binder");
        await SaveCards(id, [Card("Lightning Bolt", 4)]);

        await SaveCards(id, []);

        var rows = await _api.WithDbAsync(db =>
            db.CollectionCards.CountAsync(c => c.CollectionId == id, Ct));

        rows.ShouldBe(0);
    }

    [Test]
    public async Task A_count_below_one_is_stored_as_one()
    {
        var id = await CreateId("Binder");

        await SaveCards(id, [Card("Lightning Bolt", 0)]);

        var count = await _api.WithDbAsync(db =>
            db.CollectionCards.Where(c => c.CollectionId == id).Select(c => c.Count).SingleAsync(Ct));

        count.ShouldBe(1);
    }

    [Test]
    public async Task A_stranger_cannot_write_to_my_collection()
    {
        var id = await CreateId("Binder");

        var response = await Put(
            _stranger,
            $"/collections/{id}/cards",
            new { cards = new[] { Card("Black Lotus", 1) } });

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_stranger_cannot_rename_my_collection()
    {
        var id = await CreateId("Binder");

        var response = await Put(
            _stranger,
            $"/collections/{id}",
            new { name = "Theirs now", isPrivate = false });

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_stranger_cannot_delete_my_collection()
    {
        var id = await CreateId("Binder");

        var response = await Send(_stranger, HttpMethod.Delete, $"/collections/{id}", null);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _api.WithDbAsync(db => db.Collections.CountAsync(Ct))).ShouldBe(1);
    }

    [Test]
    public async Task Deleting_a_collection_takes_its_cards_with_it()
    {
        var id = await CreateId("Binder");
        await SaveCards(id, [Card("Lightning Bolt", 4)]);

        await Send(_owner, HttpMethod.Delete, $"/collections/{id}", null);

        (await _api.WithDbAsync(db => db.CollectionCards.CountAsync(Ct))).ShouldBe(0);
    }

    [Test]
    public async Task Signing_out_closes_the_collection_list()
    {
        using var anonymous = _api.NewBrowser();

        (await anonymous.GetAsync(new Uri("/collections", UriKind.Relative), Ct))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task The_description_is_stored_as_written()
    {
        // ⚠ Markdown source, never HTML. The server stores exactly what was typed; the client
        // renders it to elements.
        const string Markdown = "# Binder\n\n[link](https://example.com) and <script>alert(1)</script>";

        var id = await CreateId("Binder", description: Markdown);

        var stored = await _api.WithDbAsync(db =>
            db.Collections.Where(c => c.CollectionId == id).Select(c => c.Description).SingleAsync(Ct));

        stored.ShouldBe(Markdown);
    }

    private static object Card(string name, int count) => new
    {
        scryfallId = (string?)null,
        name,
        setCode = (string?)null,
        setName = (string?)null,
        foil = false,
        isCommander = false,
        count,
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
        string? description = null) =>
        Post(_owner, "/collections", new { name, description, isPrivate });

    private async Task<int> CreateId(string name, bool isPrivate = false, string? description = null)
    {
        var response = await Create(name, isPrivate, description);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);

        return (await response.Content.ReadFromJsonAsync<Summary>(Ct))!.Id;
    }

    private async Task SaveCards(int id, object[] cards)
    {
        var response = await Put(_owner, $"/collections/{id}/cards", new { cards });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static Task<HttpResponseMessage> Post(HttpClient client, string route, object? body) =>
        Send(client, HttpMethod.Post, route, body);

    private static Task<HttpResponseMessage> Put(HttpClient client, string route, object? body) =>
        Send(client, HttpMethod.Put, route, body);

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

    private sealed record Summary(int Id, string Name, bool IsPrivate, int DistinctCards, int TotalCards, int Views);

    private sealed record View(int Id, string Name, string? Description, bool IsPrivate, bool Mine);

    private sealed record Viewed(int Id, int Views);
}
