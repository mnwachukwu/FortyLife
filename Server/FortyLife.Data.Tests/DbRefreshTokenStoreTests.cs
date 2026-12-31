using Microsoft.Extensions.Time.Testing;
using Microsoft.EntityFrameworkCore;
using Pluperfect.Jwt;
using Shouldly;

namespace FortyLife.Data.Tests;

public sealed class DbRefreshTokenStoreTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);

    private SqliteDatabaseHost _host = null!;
    private FakeTimeProvider _clock = null!;

    private static CancellationToken Ct => TestContext.CurrentContext.CancellationToken;

    [SetUp]
    public async Task SetUp()
    {
        _host = new SqliteDatabaseHost();
        await _host.PrepareAsync(string.Empty, Ct);
        _clock = new FakeTimeProvider(Now);
    }

    [TearDown]
    public async Task TearDown() => await _host.DisposeAsync();

    [Test]
    public async Task A_live_token_redeems_and_reports_its_subject()
    {
        await Create("live", subjectId: "7", subjectName: "matt@example.com", persistent: true);

        var result = await Redeem("live", "next");

        result.Outcome.ShouldBe(RefreshOutcome.Ok);
        result.SubjectId.ShouldBe("7");
        result.SubjectName.ShouldBe("matt@example.com");
        result.Persistent.ShouldBeTrue();
    }

    [Test]
    public async Task Redeeming_rotates_the_old_token_onto_the_new_one()
    {
        await Create("live");

        await Redeem("live", "next");

        await using var db = _host.NewContext();
        var old = await db.RefreshTokens.SingleAsync(t => t.TokenHash == "live", Ct);
        var fresh = await db.RefreshTokens.SingleAsync(t => t.TokenHash == "next", Ct);

        old.RevokedUtc.ShouldBe(Now);
        old.RevokedReason.ShouldBe("Rotated.");
        old.ReplacedByHash.ShouldBe("next");
        fresh.RevokedUtc.ShouldBeNull();
    }

    [Test]
    public async Task An_unknown_token_is_unknown()
    {
        (await Redeem("never issued", "next")).Outcome.ShouldBe(RefreshOutcome.Unknown);
    }

    [Test]
    public async Task An_unknown_token_writes_nothing()
    {
        await Redeem("never issued", "next");

        await using var db = _host.NewContext();
        (await db.RefreshTokens.CountAsync(Ct)).ShouldBe(0);
    }

    [Test]
    public async Task A_token_past_its_expiry_is_expired()
    {
        await Create("live", expiresIn: TimeSpan.FromMinutes(5));
        _clock.Advance(TimeSpan.FromMinutes(6));

        (await Redeem("live", "next")).Outcome.ShouldBe(RefreshOutcome.Expired);
    }

    [Test]
    public async Task An_expired_token_mints_no_replacement()
    {
        await Create("live", expiresIn: TimeSpan.FromMinutes(5));
        _clock.Advance(TimeSpan.FromMinutes(6));

        await Redeem("live", "next");

        await using var db = _host.NewContext();
        (await db.RefreshTokens.AnyAsync(t => t.TokenHash == "next", Ct)).ShouldBeFalse();
    }

    [Test]
    public async Task A_token_cannot_be_redeemed_twice()
    {
        await Create("live");
        await Redeem("live", "second");

        (await Redeem("live", "third")).Outcome.ShouldBe(RefreshOutcome.Replayed);
    }

    [Test]
    public async Task A_replay_still_reports_whose_token_it_was()
    {
        await Create("live", subjectId: "7", subjectName: "matt@example.com");
        await Redeem("live", "second");

        var result = await Redeem("live", "stolen");

        result.SubjectId.ShouldBe("7");
        result.SubjectName.ShouldBe("matt@example.com");
    }

    [Test]
    public async Task An_expired_token_still_reports_whose_token_it_was()
    {
        await Create("live", subjectId: "7", expiresIn: TimeSpan.FromMinutes(5));
        _clock.Advance(TimeSpan.FromMinutes(6));

        (await Redeem("live", "next")).SubjectId.ShouldBe("7");
    }

    [Test]
    public async Task A_replay_revokes_every_live_token_for_that_subject()
    {
        // Two devices, then the first token is replayed: both sessions die and the holder of the
        // stolen token gains nothing.
        await Create("phone", subjectId: "7");
        await Create("laptop", subjectId: "7");
        await Redeem("phone", "phone2");

        await Redeem("phone", "stolen");

        await using var db = _host.NewContext();
        (await db.RefreshTokens.Where(t => t.SubjectId == "7" && t.RevokedUtc == null).CountAsync(Ct))
            .ShouldBe(0);
    }

    [Test]
    public async Task A_replay_marks_the_reason_so_the_audit_trail_separates_it_from_a_rotation()
    {
        await Create("phone", subjectId: "7");
        await Create("laptop", subjectId: "7");
        await Redeem("phone", "phone2");

        await Redeem("phone", "stolen");

        await using var db = _host.NewContext();
        var laptop = await db.RefreshTokens.SingleAsync(t => t.TokenHash == "laptop", Ct);

        laptop.RevokedReason.ShouldBe("Refresh token replayed.");
        laptop.ReplacedByHash.ShouldBeNull();
    }

    [Test]
    public async Task A_replay_does_not_touch_another_account()
    {
        await Create("mine", subjectId: "7");
        await Create("theirs", subjectId: "8");
        await Redeem("mine", "mine2");

        await Redeem("mine", "stolen");

        await using var db = _host.NewContext();
        (await db.RefreshTokens.SingleAsync(t => t.TokenHash == "theirs", Ct)).RevokedUtc.ShouldBeNull();
    }

    [Test]
    public async Task A_replay_mints_no_replacement()
    {
        await Create("live");
        await Redeem("live", "second");

        await Redeem("live", "stolen");

        await using var db = _host.NewContext();
        (await db.RefreshTokens.AnyAsync(t => t.TokenHash == "stolen", Ct)).ShouldBeFalse();
    }

    [Test]
    public async Task Signing_out_revokes_the_one_token()
    {
        await Create("phone", subjectId: "7");
        await Create("laptop", subjectId: "7");

        await Store(_host.NewContext()).RevokeAsync("phone", "signed out", Ct);

        await using var db = _host.NewContext();
        (await db.RefreshTokens.SingleAsync(t => t.TokenHash == "phone", Ct)).RevokedReason.ShouldBe("signed out");
        (await db.RefreshTokens.SingleAsync(t => t.TokenHash == "laptop", Ct)).RevokedUtc.ShouldBeNull();
    }

    [Test]
    public async Task Changing_a_password_can_sign_every_device_out()
    {
        await Create("phone", subjectId: "7");
        await Create("laptop", subjectId: "7");

        await Store(_host.NewContext()).RevokeAllAsync("7", "password changed", Ct);

        await using var db = _host.NewContext();
        (await db.RefreshTokens.CountAsync(t => t.RevokedReason == "password changed", Ct)).ShouldBe(2);
    }

    [Test]
    public async Task Dead_rows_are_deleted_and_live_ones_are_kept()
    {
        await Create("live", expiresIn: TimeSpan.FromDays(30));
        await Create("stale", expiresIn: TimeSpan.FromMinutes(1));
        await Create("killed");
        await Store(_host.NewContext()).RevokeAsync("killed", "signed out", Ct);

        var removed = await Store(_host.NewContext()).DeleteDeadAsync(Now.AddDays(1), Ct);

        removed.ShouldBe(2);

        await using var db = _host.NewContext();
        (await db.RefreshTokens.SingleAsync(Ct)).TokenHash.ShouldBe("live");
    }

    private async Task Create(
        string hash,
        string subjectId = "7",
        string subjectName = "matt@example.com",
        bool persistent = false,
        TimeSpan? expiresIn = null)
    {
        await using var db = _host.NewContext();

        await Store(db).CreateAsync(
            subjectId,
            subjectName,
            hash,
            _clock.GetUtcNow().Add(expiresIn ?? TimeSpan.FromDays(14)),
            "203.0.113.5",
            persistent,
            Ct);
    }

    private async Task<RefreshResult> Redeem(string presented, string replacement)
    {
        await using var db = _host.NewContext();

        return await Store(db).RedeemAsync(
            presented,
            replacement,
            _clock.GetUtcNow().AddDays(14),
            "203.0.113.5",
            Ct);
    }

    private DbRefreshTokenStore Store(FortyLifeDbContext db) => new(db, _clock);
}
