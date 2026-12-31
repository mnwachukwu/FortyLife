using System.Net;
using System.Net.Http.Json;
using Shouldly;

namespace FortyLife.Api.Tests;

public sealed class AccountTests
{
    private FortyLifeApiFactory _api = null!;
    private HttpClient _owner = null!;

    private static CancellationToken Ct => TestContext.CurrentContext.CancellationToken;

    [SetUp]
    public async Task SetUp()
    {
        _api = new FortyLifeApiFactory();
        _owner = _api.NewBrowser();

        await _api.AddUserAsync(email: "owner@example.com", displayName: "Jace");
        await SignIn(_owner, "owner@example.com");
    }

    [TearDown]
    public void TearDown()
    {
        _owner.Dispose();
        _api.Dispose();
    }

    [Test]
    public async Task An_account_reports_its_own_profile()
    {
        var account = await _owner.GetFromJsonAsync<AccountView>("/account", Ct);

        account!.Email.ShouldBe("owner@example.com");
        account.DisplayName.ShouldBe("Jace");
        account.AboutMe.ShouldBeNull();
        account.DeckCount.ShouldBe(0);
        account.CollectionCount.ShouldBe(0);
        account.RecentDecks.ShouldBeEmpty();
        account.RecentCollections.ShouldBeEmpty();
    }

    [Test]
    public async Task Signing_out_hides_the_account()
    {
        using var anonymous = _api.NewBrowser();

        (await anonymous.GetAsync("/account", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task The_display_name_and_about_me_are_saved()
    {
        var response = await Put("/account", new { displayName = "Chandra", aboutMe = "I like **fire**." });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        var account = await _owner.GetFromJsonAsync<AccountView>("/account", Ct);

        account!.DisplayName.ShouldBe("Chandra");
        account.AboutMe.ShouldBe("I like **fire**.");
    }

    [Test]
    public async Task About_me_is_stored_as_markdown_source_rather_than_sanitized()
    {
        // The renderer is what makes this safe, and it works on source. The server storing it
        // unchanged is the design, not an oversight.
        const string Hostile = "<script>alert(1)</script> [x](javascript:alert(2))";

        await Put("/account", new { displayName = "Jace", aboutMe = Hostile });

        var account = await _owner.GetFromJsonAsync<AccountView>("/account", Ct);

        account!.AboutMe.ShouldBe(Hostile);
    }

    [Test]
    public async Task An_empty_about_me_is_stored_as_absent()
    {
        await Put("/account", new { displayName = "Jace", aboutMe = "I said something." });
        await Put("/account", new { displayName = "Jace", aboutMe = "   " });

        var account = await _owner.GetFromJsonAsync<AccountView>("/account", Ct);

        account!.AboutMe.ShouldBeNull();
    }

    [Test]
    public async Task A_display_name_that_is_too_short_is_refused()
    {
        var response = await Put("/account", new { displayName = "a", aboutMe = (string?)null });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task The_display_name_reaches_auth_me_so_the_header_can_show_it()
    {
        await Put("/account", new { displayName = "Liliana", aboutMe = (string?)null });

        var me = await _owner.GetFromJsonAsync<MeShape>("/auth/me", Ct);

        me!.SignedIn.ShouldBeTrue();
        me.DisplayName.ShouldBe("Liliana");
    }

    [Test]
    public async Task A_signed_out_me_still_answers_with_the_display_name_field()
    {
        using var anonymous = _api.NewBrowser();

        var me = await anonymous.GetFromJsonAsync<MeShape>("/auth/me", Ct);

        me!.SignedIn.ShouldBeFalse();
        me.DisplayName.ShouldBeNull();
    }

    [Test]
    public async Task Decks_and_collections_are_listed_newest_first_and_counted()
    {
        await Post("/decks", new { name = "First deck", description = (string?)null, format = 0, isPrivate = false });
        await Post("/decks", new { name = "Second deck", description = (string?)null, format = 0, isPrivate = true });
        await Post("/collections", new { name = "Binder", description = (string?)null, isPrivate = false });

        var account = await _owner.GetFromJsonAsync<AccountView>("/account", Ct);

        account!.DeckCount.ShouldBe(2);
        account.CollectionCount.ShouldBe(1);
        account.RecentDecks.Count.ShouldBe(2);
        account.RecentDecks[0].Name.ShouldBe("Second deck");
        account.RecentDecks[0].IsPrivate.ShouldBeTrue();
        account.RecentCollections.ShouldHaveSingleItem().Name.ShouldBe("Binder");
    }

    [Test]
    public async Task Another_users_decks_are_not_counted()
    {
        await _api.AddUserAsync(email: "stranger@example.com", displayName: "Stranger");

        using var stranger = _api.NewBrowser();
        await SignIn(stranger, "stranger@example.com");
        await Send(stranger, HttpMethod.Post, "/decks",
            new { name = "Theirs", description = (string?)null, format = 0, isPrivate = false });

        var account = await _owner.GetFromJsonAsync<AccountView>("/account", Ct);

        account!.DeckCount.ShouldBe(0);
    }

    private static async Task SignIn(HttpClient client, string email)
    {
        var response = await Send(
            client,
            HttpMethod.Post,
            "/auth/login",
            new { email, password = FortyLifeApiFactory.Password, rememberMe = false });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private Task<HttpResponseMessage> Put(string route, object body) =>
        Send(_owner, HttpMethod.Put, route, body);

    private Task<HttpResponseMessage> Post(string route, object body) =>
        Send(_owner, HttpMethod.Post, route, body);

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

    private sealed record MeShape(bool SignedIn, int? Id, string? Email, string? DisplayName, bool EmailConfirmed);

    private sealed record AccountView(
        int Id,
        string Email,
        string DisplayName,
        string? AboutMe,
        DateTimeOffset CreatedUtc,
        bool EmailConfirmed,
        int DeckCount,
        int CollectionCount,
        IReadOnlyList<AccountDeckShape> RecentDecks,
        IReadOnlyList<AccountCollectionShape> RecentCollections);

    private sealed record AccountDeckShape(int Id, string Name, int Format, bool IsPrivate, int Size);

    private sealed record AccountCollectionShape(int Id, string Name, bool IsPrivate, int TotalCards);
}
