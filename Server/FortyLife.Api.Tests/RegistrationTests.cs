using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace FortyLife.Api.Tests;

public sealed class RegistrationTests
{
    private const string Password = "a long enough password";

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
    public async Task Registering_creates_an_account()
    {
        (await Register()).StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var user = await _api.WithDbAsync(db => db.Users.SingleAsync(Ct));

        user.Email.ShouldBe("new@example.com");
        user.DisplayName.ShouldBe("Newcomer");
    }

    [Test]
    public async Task A_new_account_is_unconfirmed_until_the_link_is_followed()
    {
        await Register();

        (await _api.WithDbAsync(db => db.Users.SingleAsync(Ct))).EmailConfirmedUtc.ShouldBeNull();
    }

    [Test]
    public async Task Registering_sends_one_confirmation_message()
    {
        await Register();

        _api.Mail.Sent.Count.ShouldBe(1);
        _api.Mail.Last.To.Address.ShouldBe("new@example.com");
        _api.Mail.Last.Subject.ShouldContain("Confirm");
    }

    [Test]
    public async Task The_address_is_stored_lower_cased()
    {
        await Register(email: "MixedCase@Example.COM");

        (await _api.WithDbAsync(db => db.Users.SingleAsync(Ct))).Email.ShouldBe("mixedcase@example.com");
    }

    [Test]
    public async Task Mismatched_passwords_are_refused()
    {
        var response = await Post("/auth/register", new
        {
            email = "new@example.com",
            displayName = "Newcomer",
            password = Password,
            confirmPassword = "something else",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task A_short_password_is_refused()
    {
        (await Register(password: "short")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task An_address_that_already_has_an_account_is_refused()
    {
        await _api.AddUserAsync(email: "taken@example.com");

        (await Register(email: "taken@example.com")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Nothing_is_mailed_when_registration_is_refused()
    {
        await _api.AddUserAsync(email: "taken@example.com");
        await Register(email: "taken@example.com");

        _api.Mail.Sent.ShouldBeEmpty();
    }

    [Test]
    public async Task Confirming_with_the_emailed_code_confirms_the_address()
    {
        await Register();

        var response = await Post("/auth/confirm-email", new { code = _api.Mail.LastCode() });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _api.WithDbAsync(db => db.Users.SingleAsync(Ct))).EmailConfirmedUtc.ShouldNotBeNull();
    }

    [Test]
    public async Task A_confirmed_account_can_sign_in()
    {
        await Register();
        await Post("/auth/confirm-email", new { code = _api.Mail.LastCode() });

        var login = await Post("/auth/login", new
        {
            email = "new@example.com",
            password = Password,
            rememberMe = false,
        });

        login.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Following_the_link_twice_is_not_an_error()
    {
        await Register();
        var code = _api.Mail.LastCode();

        await Post("/auth/confirm-email", new { code });

        (await Post("/auth/confirm-email", new { code })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [TestCase("not-a-token")]
    [TestCase("CfDJ8AAAAAAAAAAAAAAAAAAAAAA")]
    public async Task A_code_that_is_not_a_token_is_refused(string code)
    {
        var response = await Post("/auth/confirm-email", new { code });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("invalidToken");
    }

    [Test]
    public async Task A_missing_code_is_refused_by_validation()
    {
        // [Required] answers before the action does, so this is a field error rather than the
        // one-reason-for-every-bad-token body.
        var response = await Post("/auth/confirm-email", new { code = "" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("Code");
    }

    [Test]
    public async Task A_confirmation_code_cannot_be_spent_as_a_password_reset()
    {
        // Each purpose has its own protector, so a token of one kind does not decrypt as another.
        await Register();

        var response = await Post("/auth/reset-password", new
        {
            code = _api.Mail.LastCode(),
            password = "a different long password",
            confirmPassword = "a different long password",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Asking_to_resend_always_answers_the_same_way()
    {
        await _api.AddUserAsync(email: "known@example.com", confirmed: false);

        var known = await Post("/auth/resend-confirmation", new { email = "known@example.com" });
        var unknown = await Post("/auth/resend-confirmation", new { email = "nobody@example.com" });

        known.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        unknown.StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    [Test]
    public async Task Only_an_unconfirmed_account_is_sent_another_confirmation()
    {
        await _api.AddUserAsync(email: "done@example.com", confirmed: true);

        await Post("/auth/resend-confirmation", new { email = "done@example.com" });
        await Post("/auth/resend-confirmation", new { email = "nobody@example.com" });

        _api.Mail.Sent.ShouldBeEmpty();
    }

    [Test]
    public async Task Asking_to_reset_always_answers_the_same_way()
    {
        await _api.AddUserAsync(email: "known@example.com");

        var known = await Post("/auth/forgot-password", new { email = "known@example.com" });
        var unknown = await Post("/auth/forgot-password", new { email = "nobody@example.com" });

        known.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        unknown.StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    [Test]
    public async Task An_unknown_address_is_sent_nothing()
    {
        await Post("/auth/forgot-password", new { email = "nobody@example.com" });

        _api.Mail.Sent.ShouldBeEmpty();
    }

    [Test]
    public async Task The_reset_link_sets_a_new_password()
    {
        await _api.AddUserAsync();
        await Post("/auth/forgot-password", new { email = "matt@example.com" });

        var reset = await Post("/auth/reset-password", new
        {
            code = _api.Mail.LastCode(),
            password = "a brand new long password",
            confirmPassword = "a brand new long password",
        });

        reset.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var after = _api.NewBrowser();
        var login = await Post(
            "/auth/login",
            new { email = "matt@example.com", password = "a brand new long password", rememberMe = false },
            after);

        login.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task The_old_password_stops_working()
    {
        await _api.AddUserAsync();
        await Post("/auth/forgot-password", new { email = "matt@example.com" });
        await Post("/auth/reset-password", new
        {
            code = _api.Mail.LastCode(),
            password = "a brand new long password",
            confirmPassword = "a brand new long password",
        });

        using var after = _api.NewBrowser();
        var login = await Post(
            "/auth/login",
            new { email = "matt@example.com", password = FortyLifeApiFactory.Password, rememberMe = false },
            after);

        login.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_reset_link_cannot_be_used_twice()
    {
        // Single use with nothing stored: the token carries a fingerprint of the hash it was issued
        // against, and spending it changed that hash.
        await _api.AddUserAsync();
        await Post("/auth/forgot-password", new { email = "matt@example.com" });

        var code = _api.Mail.LastCode();
        var body = new { code, password = "a brand new long password", confirmPassword = "a brand new long password" };

        (await Post("/auth/reset-password", body)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var again = await Post("/auth/reset-password", body);

        again.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await again.Content.ReadAsStringAsync(Ct)).ShouldContain("invalidToken");
    }

    [Test]
    public async Task A_reset_signs_every_device_out()
    {
        var user = await _api.AddUserAsync();

        await Post("/auth/login", new { email = user.Email, password = FortyLifeApiFactory.Password, rememberMe = false });
        await Post("/auth/forgot-password", new { email = user.Email });
        await Post("/auth/reset-password", new
        {
            code = _api.Mail.LastCode(),
            password = "a brand new long password",
            confirmPassword = "a brand new long password",
        });

        var live = await _api.WithDbAsync(db => db.RefreshTokens.CountAsync(t => t.RevokedUtc == null, Ct));

        live.ShouldBe(0);
    }

    [Test]
    public async Task A_reset_changes_the_security_stamp()
    {
        var before = (await _api.AddUserAsync()).SecurityStamp;

        await Post("/auth/forgot-password", new { email = "matt@example.com" });
        await Post("/auth/reset-password", new
        {
            code = _api.Mail.LastCode(),
            password = "a brand new long password",
            confirmPassword = "a brand new long password",
        });

        (await _api.WithDbAsync(db => db.Users.SingleAsync(Ct))).SecurityStamp.ShouldNotBe(before);
    }

    [Test]
    public async Task An_unconfirmed_account_is_not_sent_a_reset()
    {
        // Confirming is what proves the address belongs to the person asking.
        await _api.AddUserAsync(email: "pending@example.com", confirmed: false);

        await Post("/auth/forgot-password", new { email = "pending@example.com" });

        _api.Mail.Sent.ShouldBeEmpty();
    }

    private async Task<HttpResponseMessage> Register(
        string email = "new@example.com",
        string? password = null) =>
        await Post("/auth/register", new
        {
            email,
            displayName = "Newcomer",
            password = password ?? Password,
            confirmPassword = password ?? Password,
        });

    private async Task<HttpResponseMessage> Post(string route, object body, HttpClient? client = null)
    {
        var browser = client ?? _browser;
        var csrf = await browser.GetFromJsonAsync<CsrfView>("/auth/csrf", Ct);

        using var request = new HttpRequestMessage(HttpMethod.Post, route)
        {
            Content = JsonContent.Create(body),
        };

        request.Headers.Add("X-CSRF-TOKEN", csrf!.Token);
        request.Headers.Add("Origin", FortyLifeApiFactory.Origin);

        return await browser.SendAsync(request, Ct);
    }

    private sealed record CsrfView(string Token);
}
