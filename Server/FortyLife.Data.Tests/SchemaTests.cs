using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace FortyLife.Data.Tests;

/// <summary>The constraints the schema is relied on to enforce, exercised on SQLite.</summary>
public sealed class SchemaTests
{
    private SqliteDatabaseHost _host = null!;

    [SetUp]
    public async Task SetUp()
    {
        _host = new SqliteDatabaseHost();
        await _host.PrepareAsync(string.Empty, TestContext.CurrentContext.CancellationToken);
    }

    [TearDown]
    public async Task TearDown() => await _host.DisposeAsync();

    private static User NewUser(string email) => new()
    {
        Email = email,
        PasswordHash = "argon2id-placeholder",
        DisplayName = email.Split('@')[0],
        SecurityStamp = Guid.NewGuid().ToString(),
        CreatedUtc = DateTimeOffset.UtcNow,
    };

    [Test]
    public async Task Writes_and_reads_a_timestamp_as_utc()
    {
        var ct = TestContext.CurrentContext.CancellationToken;
        var when = new DateTimeOffset(2026, 12, 30, 17, 45, 09, TimeSpan.FromHours(-5));

        await using (var db = _host.NewContext())
        {
            db.Users.Add(NewUser("utc@forty.life"));
            await db.SaveChangesAsync(ct);
        }

        await using (var db = _host.NewContext())
        {
            var user = await db.Users.SingleAsync(ct);
            user.CreatedUtc = when;
            await db.SaveChangesAsync(ct);
        }

        await using (var db = _host.NewContext())
        {
            var user = await db.Users.AsNoTracking().SingleAsync(ct);

            // The offset is converted away deliberately, because MySQL has no type that keeps one.
            // What must survive is the instant, and the fact that it is UTC.
            user.CreatedUtc.ShouldBe(when);
            user.CreatedUtc.Offset.ShouldBe(TimeSpan.Zero);
        }
    }

    [Test]
    public async Task Refuses_a_second_account_on_the_same_address()
    {
        var ct = TestContext.CurrentContext.CancellationToken;

        await using (var db = _host.NewContext())
        {
            db.Users.Add(NewUser("taken@forty.life"));
            await db.SaveChangesAsync(ct);
        }

        await using (var db = _host.NewContext())
        {
            db.Users.Add(NewUser("taken@forty.life"));
            await Should.ThrowAsync<DbUpdateException>(() => db.SaveChangesAsync(ct));
        }
    }

    [Test]
    public async Task Refuses_the_same_printing_twice_in_one_collection()
    {
        var ct = TestContext.CurrentContext.CancellationToken;
        var collectionId = await NewCollectionAsync("dupes@forty.life", ct);

        await using (var db = _host.NewContext())
        {
            db.CollectionCards.Add(Card(collectionId, "Island", "e9d5aee0-5963-41db-a22b-cfea40a967a3", foil: false));
            await db.SaveChangesAsync(ct);
        }

        await using (var db = _host.NewContext())
        {
            db.CollectionCards.Add(Card(collectionId, "Island", "e9d5aee0-5963-41db-a22b-cfea40a967a3", foil: false));
            await Should.ThrowAsync<DbUpdateException>(() => db.SaveChangesAsync(ct));
        }
    }

    [Test]
    public async Task Allows_the_same_printing_foil_and_not()
    {
        var ct = TestContext.CurrentContext.CancellationToken;
        var collectionId = await NewCollectionAsync("foils@forty.life", ct);

        await using var db = _host.NewContext();
        db.CollectionCards.Add(Card(collectionId, "Island", "e9d5aee0-5963-41db-a22b-cfea40a967a3", foil: false));
        db.CollectionCards.Add(Card(collectionId, "Island", "e9d5aee0-5963-41db-a22b-cfea40a967a3", foil: true));
        await db.SaveChangesAsync(ct);

        (await db.CollectionCards.CountAsync(ct)).ShouldBe(2);
    }

    [Test]
    public async Task Allows_several_cards_that_matched_no_printing()
    {
        var ct = TestContext.CurrentContext.CancellationToken;
        var collectionId = await NewCollectionAsync("unmatched@forty.life", ct);

        // A card whose name could not be resolved is loaded with a null ScryfallId and flagged for
        // the owner to fix, rather than dropped. NULLs are distinct in a unique index, so two of
        // them coexist.
        await using var db = _host.NewContext();
        db.CollectionCards.Add(Card(collectionId, "Sol Rong", scryfallId: null, foil: false));
        db.CollectionCards.Add(Card(collectionId, "Blak Lotus", scryfallId: null, foil: false));
        await db.SaveChangesAsync(ct);

        (await db.CollectionCards.CountAsync(c => c.ScryfallId == null, ct)).ShouldBe(2);
    }

    [Test]
    public async Task Deleting_a_collection_takes_its_cards()
    {
        var ct = TestContext.CurrentContext.CancellationToken;
        var collectionId = await NewCollectionAsync("cascade@forty.life", ct);

        await using (var db = _host.NewContext())
        {
            db.CollectionCards.Add(Card(collectionId, "Island", "e9d5aee0-5963-41db-a22b-cfea40a967a3", foil: false));
            await db.SaveChangesAsync(ct);
        }

        await using (var db = _host.NewContext())
        {
            db.Collections.Remove(await db.Collections.SingleAsync(ct));
            await db.SaveChangesAsync(ct);
        }

        await using (var db = _host.NewContext())
        {
            (await db.CollectionCards.CountAsync(ct)).ShouldBe(0);
        }
    }

    private async Task<int> NewCollectionAsync(string email, CancellationToken ct)
    {
        await using var db = _host.NewContext();

        var user = NewUser(email);
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);

        var collection = new Collection
        {
            UserId = user.Id,
            Name = "Binder",
            CreatedUtc = DateTimeOffset.UtcNow,
            UpdatedUtc = DateTimeOffset.UtcNow,
        };
        db.Collections.Add(collection);
        await db.SaveChangesAsync(ct);

        return collection.CollectionId;
    }

    private static CollectionCard Card(int collectionId, string name, string? scryfallId, bool foil) => new()
    {
        CollectionId = collectionId,
        Name = name,
        ScryfallId = scryfallId,
        Foil = foil,
        Count = 1,
        AddedUtc = DateTimeOffset.UtcNow,
    };
}
