using System.Text.Json;
using FortyLife.Cards;
using Microsoft.EntityFrameworkCore;

namespace FortyLife.Data;

/// <summary>One printing, as Scryfall last reported it. A bulk import writes these same rows.</summary>
public sealed class CachedCard
{
    public required string ScryfallId { get; set; }

    public required string Name { get; set; }

    public required string SetCode { get; set; }

    /// <summary>The <see cref="Card"/> as JSON.</summary>
    public required string Payload { get; set; }

    public DateTimeOffset FetchedUtc { get; set; }
}

/// <summary>
/// Which printing Scryfall chose for a name, so a lookup by name alone survives a restart. Scryfall
/// picks the default printing itself, and that choice cannot be reproduced locally.
/// </summary>
public sealed class CardLookup
{
    public required string Name { get; set; }

    /// <summary>Empty when the lookup named no set.</summary>
    public required string SetCode { get; set; }

    public required string ScryfallId { get; set; }

    public DateTimeOffset FetchedUtc { get; set; }
}

public sealed class DbCardStore(FortyLifeDbContext db) : ICardStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<StoredCard?> GetByIdAsync(string scryfallId, CancellationToken ct)
    {
        var row = await db.CachedCards.AsNoTracking()
            .FirstOrDefaultAsync(c => c.ScryfallId == scryfallId, ct);

        return Read(row);
    }

    public async Task<StoredCard?> GetByNameAsync(string name, string? setCode, CancellationToken ct)
    {
        var set = setCode ?? "";

        var row = await db.CardLookups.AsNoTracking()
            .Where(l => l.Name == name && l.SetCode == set)
            .Join(db.CachedCards.AsNoTracking(), l => l.ScryfallId, c => c.ScryfallId, (l, c) => c)
            .FirstOrDefaultAsync(ct);

        return Read(row);
    }

    public async Task<IReadOnlyList<StoredCard>> GetManyAsync(
        IReadOnlyList<CardIdentifier> identifiers,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(identifiers);

        if (identifiers.Count == 0)
        {
            return [];
        }

        var names = identifiers.Select(i => i.Name).Distinct().ToList();

        // One query for the batch, then matched in memory: a per-identifier query would undo the
        // point of batching upstream.
        var lookups = await db.CardLookups.AsNoTracking()
            .Where(l => names.Contains(l.Name))
            .Join(db.CachedCards.AsNoTracking(), l => l.ScryfallId, c => c.ScryfallId, (l, c) => new { l, c })
            .ToListAsync(ct);

        var wanted = identifiers
            .Select(i => (i.Name, Set: i.SetCode ?? ""))
            .ToHashSet();

        return lookups
            .Where(row => wanted.Contains((row.l.Name, row.l.SetCode)))
            .Select(row => Read(row.c))
            .OfType<StoredCard>()
            .ToList();
    }

    public async Task SaveAsync(IReadOnlyList<Card> cards, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cards);

        if (cards.Count == 0)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var ids = cards.Select(c => c.ScryfallId).ToList();

        var existing = await db.CachedCards
            .Where(c => ids.Contains(c.ScryfallId))
            .ToDictionaryAsync(c => c.ScryfallId, ct);

        foreach (var card in cards)
        {
            var payload = JsonSerializer.Serialize(card, Json);

            if (existing.TryGetValue(card.ScryfallId, out var row))
            {
                row.Name = card.Name;
                row.SetCode = card.SetCode;
                row.Payload = payload;
                row.FetchedUtc = now;
            }
            else
            {
                db.CachedCards.Add(new CachedCard
                {
                    ScryfallId = card.ScryfallId,
                    Name = card.Name,
                    SetCode = card.SetCode,
                    Payload = payload,
                    FetchedUtc = now,
                });
            }

            await UpsertOwnLookupAsync(card, now, ct);

        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>A printing is always the answer for its own name and set.</summary>
    private async Task UpsertOwnLookupAsync(Card card, DateTimeOffset now, CancellationToken ct)
    {
        var lookup = await db.CardLookups
            .FirstOrDefaultAsync(l => l.Name == card.Name && l.SetCode == card.SetCode, ct);

        if (lookup is null)
        {
            db.CardLookups.Add(new CardLookup
            {
                Name = card.Name,
                SetCode = card.SetCode,
                ScryfallId = card.ScryfallId,
                FetchedUtc = now,
            });
        }
        else
        {
            lookup.ScryfallId = card.ScryfallId;
            lookup.FetchedUtc = now;
        }
    }

    public async Task SaveLookupAsync(
        string name,
        string? setCode,
        string scryfallId,
        CancellationToken ct)
    {
        var set = setCode ?? "";

        var lookup = await db.CardLookups.FirstOrDefaultAsync(l => l.Name == name && l.SetCode == set, ct);

        if (lookup is null)
        {
            db.CardLookups.Add(new CardLookup
            {
                Name = name,
                SetCode = set,
                ScryfallId = scryfallId,
                FetchedUtc = DateTimeOffset.UtcNow,
            });
        }
        else
        {
            lookup.ScryfallId = scryfallId;
            lookup.FetchedUtc = DateTimeOffset.UtcNow;
        }

        await db.SaveChangesAsync(ct);
    }

    private static StoredCard? Read(CachedCard? row)
    {
        if (row is null)
        {
            return null;
        }

        var card = JsonSerializer.Deserialize<Card>(row.Payload, Json);

        return card is null ? null : new StoredCard(card, row.FetchedUtc);
    }
}
