using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace FortyLife.Api.Tests;

public sealed class AuthTests
{
    private FortyLifeApiFactory _api = null!;
    private HttpClient _browser = null!;

    private static CancellationToken Ct => TestContext.CurrentContext.CancellationToken;

    [SetUp]
    public void SetUp()
    {
        _api = new FortyLifeApiFactory();
        _browser = _api.NewBrowser();
    }

    [TearDown]
    public void TearDown()
    {
        _browser.Dispose();
        _api.Dispose();
    }

    [Test]
    public async Task A_card_route_is_open_to_anyone()
    {
        // Deny by default is the fallback policy, so this proves the public routes said otherwise.
        var response = await _browser.GetAsync("/health", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Signing_out_without_a_session_is_refused()
    {
        var response = await Post("/auth/logout", null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_post_without_a_csrf_token_is_refused()
    {
        await _api.AddUserAsync();

        // No /auth/csrf call, so no token and no antiforgery cookie.
        var response = await _browser.PostAsJsonAsync(
            "/auth/login",
            new { email = "matt@example.com", password = FortyLifeApiFactory.Password, rememberMe = false },
            Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task The_right_password_signs_in()
    {
        await _api.AddUserAsync();

        var response = await Login();

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Signing_in_names_the_user()
    {
        await _api.AddUserAsync();
        await Login();

        var me = await _browser.GetFromJsonAsync<MeView>("/auth/me", Ct);

        me!.SignedIn.ShouldBeTrue();
        me.Email.ShouldBe("matt@example.com");
    }

    [Test]
    public async Task Nobody_is_signed_in_to_begin_with()
    {
        (await SignedInAsync()).ShouldBeFalse();
    }

    [Test]
    public async Task The_wrong_password_is_refused()
    {
        await _api.AddUserAsync();

        var response = await Login(password: "wrong");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task An_unknown_address_answers_exactly_as_a_wrong_password_does()
    {
        // The whole point: nothing in the response distinguishes "no such account" from
        // "wrong password", or the endpoint enumerates addresses.
        await _api.AddUserAsync();

        var wrong = await Login(password: "wrong");
        var wrongBody = await wrong.Content.ReadAsStringAsync(Ct);

        using var other = _api.NewBrowser();
        var unknown = await Login(email: "nobody@example.com", client: other);

        unknown.StatusCode.ShouldBe(wrong.StatusCode);
        (await unknown.Content.ReadAsStringAsync(Ct)).ShouldBe(wrongBody);
    }

    [Test]
    public async Task An_unconfirmed_address_is_told_so_rather_than_signed_in()
    {
        await _api.AddUserAsync(confirmed: false);

        var response = await Login();

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("notConfirmed");
    }

    [Test]
    public async Task An_unconfirmed_account_gets_no_session()
    {
        await _api.AddUserAsync(confirmed: false);
        await Login();

        (await SignedInAsync()).ShouldBeFalse();
    }

    [Test]
    public async Task Five_wrong_passwords_lock_the_account()
    {
        await _api.AddUserAsync();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            await Login(password: "wrong");
        }

        var locked = await Login();

        locked.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await locked.Content.ReadAsStringAsync(Ct)).ShouldContain("lockedOut");
    }

    [Test]
    public async Task A_lockout_is_recorded_on_the_account()
    {
        await _api.AddUserAsync();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            await Login(password: "wrong");
        }

        var user = await _api.WithDbAsync(db => db.Users.SingleAsync(Ct));

        user.LockoutEndUtc.ShouldNotBeNull();
    }

    [Test]
    public async Task A_correct_password_clears_the_failures_before_the_lockout()
    {
        await _api.AddUserAsync();

        await Login(password: "wrong");
        await Login(password: "wrong");
        await Login();

        var user = await _api.WithDbAsync(db => db.Users.SingleAsync(Ct));

        user.FailedLoginCount.ShouldBe(0);
    }

    [Test]
    public async Task Refreshing_rotates_the_token()
    {
        await _api.AddUserAsync();
        await Login();

        var response = await Post("/auth/refresh", null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        var tokens = await _api.WithDbAsync(db => db.RefreshTokens.OrderBy(t => t.Id).ToListAsync(Ct));

        tokens.Count.ShouldBe(2);
        tokens[0].RevokedReason.ShouldBe("Rotated.");
        tokens[0].ReplacedByHash.ShouldBe(tokens[1].TokenHash);
        tokens[1].RevokedUtc.ShouldBeNull();
    }

    [Test]
    public async Task Refreshing_without_a_session_is_refused()
    {
        await Csrf();

        var response = await Post("/auth/refresh", null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Signing_out_revokes_the_refresh_token()
    {
        await _api.AddUserAsync();
        await Login();

        (await Post("/auth/logout", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var token = await _api.WithDbAsync(db => db.RefreshTokens.SingleAsync(Ct));

        token.RevokedReason.ShouldBe("Signed out.");
    }

    [Test]
    public async Task Signing_out_ends_the_session()
    {
        await _api.AddUserAsync();
        await Login();
        await Post("/auth/logout", null);

        (await SignedInAsync()).ShouldBeFalse();
    }

    [Test]
    public async Task A_replayed_refresh_token_cannot_be_used_after_a_sign_out()
    {
        await _api.AddUserAsync();
        await Login();
        await Post("/auth/refresh", null);
        await Post("/auth/logout", null);

        var again = await Post("/auth/refresh", null);

        again.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private async Task<string> Csrf(HttpClient? client = null)
    {
        var token = await (client ?? _browser).GetFromJsonAsync<CsrfView>("/auth/csrf", Ct);

        return token!.Token;
    }

    private async Task<HttpResponseMessage> Login(
        string email = "matt@example.com",
        string? password = null,
        HttpClient? client = null) =>
        await Post(
            "/auth/login",
            new { email, password = password ?? FortyLifeApiFactory.Password, rememberMe = false },
            client);

    private async Task<HttpResponseMessage> Post(string route, object? body, HttpClient? client = null)
    {
        var browser = client ?? _browser;

        using var request = new HttpRequestMessage(HttpMethod.Post, route);

        request.Headers.Add("X-CSRF-TOKEN", await Csrf(browser));
        request.Headers.Add("Origin", FortyLifeApiFactory.Origin);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await browser.SendAsync(request, Ct);
    }

    private sealed record CsrfView(string Token);

    private async Task<bool> SignedInAsync() =>
        (await _browser.GetFromJsonAsync<MeView>("/auth/me", Ct))!.SignedIn;

    private sealed record MeView(bool SignedIn, int? Id, string? Email, bool EmailConfirmed);
}
