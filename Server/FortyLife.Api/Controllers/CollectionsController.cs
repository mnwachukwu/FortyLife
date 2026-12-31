using System.ComponentModel.DataAnnotations;
using FortyLife.Api.Auth;
using FortyLife.Application;
using FortyLife.Cards;
using FortyLife.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FortyLife.Api.Controllers;

/// <summary>
/// Collections. Writes are one transaction on one <see cref="FortyLifeDbContext"/> — the old
/// <c>AddOrUpdateUserCollectionCard</c> deleted through a second nested context that committed on its
/// own, so a failure between the delete and the re-insert lost the whole collection.
/// </summary>
[ApiController]
[Route("collections")]
public sealed class CollectionsController(
    FortyLifeDbContext db,
    ICardSource cards,
    TimeProvider time) : ControllerBase
{
    /// <summary>A collection holds at most this many rows. The import endpoint caps resolution.</summary>
    private const int MaxCards = 10_000;

    [HttpGet]
    public async Task<IReadOnlyList<CollectionSummary>> Mine(CancellationToken ct) =>
        await db.Collections
            .Where(c => c.UserId == User.UserId())
            .OrderByDescending(c => c.UpdatedUtc)
            .Select(c => new CollectionSummary(
                c.CollectionId,
                c.Name,
                c.IsPrivate,
                c.Cards.Count,
                c.Cards.Sum(card => card.Count),
                c.Views,
                c.CreatedUtc,
                c.UpdatedUtc))
            .ToListAsync(ct);

    /// <summary>
    /// One collection with its cards.
    /// </summary>
    /// <remarks>
    /// ⚠ A private collection somebody else asks for answers 404, not 403: a 403 confirms it exists,
    /// which is the thing being kept private.
    /// </remarks>
    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<ActionResult<CollectionView>> ById(int id, CancellationToken ct)
    {
        var collection = await db.Collections
            .Include(c => c.Cards)
            .Include(c => c.User)
            .AsSplitQuery()
            .FirstOrDefaultAsync(c => c.CollectionId == id, ct);

        if (collection is null)
        {
            return NotFound();
        }

        var mine = User.Identity?.IsAuthenticated == true && collection.UserId == User.UserId();

        if (collection.IsPrivate && !mine)
        {
            return NotFound();
        }

        // Counted for visitors only, so opening your own collection does not inflate it. Updated
        // without loading the row again.
        if (!mine)
        {
            await db.Collections
                .Where(c => c.CollectionId == id)
                .ExecuteUpdateAsync(set => set.SetProperty(c => c.Views, c => c.Views + 1), ct);

            // ⚠ ExecuteUpdateAsync does not touch the entity already loaded above, so without this
            // the visitor is served the count from before their own visit — the first one sees 0.
            collection.Views++;
        }

        return Describe(collection, mine);
    }

    [HttpPost]
    public async Task<ActionResult<CollectionSummary>> Create(CollectionRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        var now = time.GetUtcNow();
        var collection = new Collection
        {
            UserId = User.UserId(),
            Name = request.Name.Trim(),
            Description = request.Description,
            IsPrivate = request.IsPrivate,
            CreatedUtc = now,
            UpdatedUtc = now,
        };

        db.Collections.Add(collection);
        await db.SaveChangesAsync(ct);

        return CreatedAtAction(
            nameof(ById),
            new { id = collection.CollectionId },
            Summarize(collection, 0, 0));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<CollectionSummary>> Update(
        int id,
        CollectionRequest request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await Owned(id, ct) is not { } collection)
        {
            return NotFound();
        }

        collection.Name = request.Name.Trim();
        collection.Description = request.Description;
        collection.IsPrivate = request.IsPrivate;
        collection.UpdatedUtc = time.GetUtcNow();

        await db.SaveChangesAsync(ct);

        var counts = await Counts(id, ct);

        return Summarize(collection, counts.Distinct, counts.Total);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        if (await Owned(id, ct) is not { } collection)
        {
            return NotFound();
        }

        db.Collections.Remove(collection);
        await db.SaveChangesAsync(ct);

        return NoContent();
    }

    /// <summary>
    /// Replaces the whole card list.
    /// </summary>
    /// <remarks>
    /// ⚠ One transaction: the delete and the insert commit together or not at all. Saving a list is
    /// a replacement rather than a merge, because the client holds the authoritative list and a
    /// merge cannot express a removal.
    /// </remarks>
    [HttpPut("{id:int}/cards")]
    public async Task<ActionResult<CollectionView>> SaveCards(
        int id,
        CollectionCardsRequest request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Cards.Count > MaxCards)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Too many cards",
                Detail = $"A collection holds at most {MaxCards} rows.",
            });
        }

        if (await Owned(id, ct) is not { } collection)
        {
            return NotFound();
        }

        var now = time.GetUtcNow();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        await db.CollectionCards.Where(c => c.CollectionId == id).ExecuteDeleteAsync(ct);

        db.CollectionCards.AddRange(request.Cards.Select(card => new CollectionCard
        {
            CollectionId = id,
            ScryfallId = card.ScryfallId,
            Name = card.Name.Trim(),
            SetCode = card.SetCode,
            SetName = card.SetName,
            Foil = card.Foil,
            IsCommander = card.IsCommander,
            Count = card.Count < 1 ? 1 : card.Count,
            AddedUtc = now,
        }));

        collection.UpdatedUtc = now;

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        await db.Entry(collection).Collection(c => c.Cards).LoadAsync(ct);

        return Describe(collection, mine: true);
    }

    /// <summary>
    /// Resolves a pasted list against Scryfall without writing anything.
    /// </summary>
    /// <remarks>
    /// Separate from the save on purpose: that split is what makes a hundred-card save fast, because
    /// the save writes rows the client already holds rather than reaching Scryfall under a
    /// transaction.
    /// </remarks>
    [HttpPost("import")]
    public async Task<ActionResult<ImportResult>> Import(ImportRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        var parsed = CardList.Parse(request.RawList);

        if (parsed.Entries.Count == 0)
        {
            return new ImportResult([], [], [.. parsed.Errors]);
        }

        if (parsed.Entries.Count > MaxCards)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Too many cards",
                Detail = $"A collection holds at most {MaxCards} rows.",
            });
        }

        // Both readings of an ambiguous line go in the same batch, so resolving one costs no extra
        // round trip. A name Scryfall does not know comes back in `missing` and is simply not used.
        var identifiers = parsed.Entries
            .Select(entry => new CardIdentifier(entry.Name, entry.SetCode))
            .Concat(parsed.Entries
                .Where(entry => entry.NameIfCountIsPartOfIt is not null)
                .Select(entry => new CardIdentifier(entry.NameIfCountIsPartOfIt!, entry.SetCode)))
            .Distinct()
            .ToList();

        var (found, missing) = await cards.GetManyAsync(identifiers, ct);

        // Keyed by name and set so an entry finds the printing it asked for. Scryfall matches a name
        // case-insensitively, so the key does too.
        var printings = found
            .GroupBy(card => Key(card.Name, card.SetCode))
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

        var byName = found
            .GroupBy(card => card.Name)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

        Card? Resolve(string name, string? setCode) => setCode is null
            ? byName.GetValueOrDefault(name)
            : printings.GetValueOrDefault(Key(name, setCode)) ?? byName.GetValueOrDefault(name);

        var resolved = new List<ResolvedCard>(parsed.Entries.Count);
        var unresolved = new List<CardListEntry>();

        foreach (var original in parsed.Entries)
        {
            var entry = original;

            // ⚠ A line that began with a bare number is resolved by asking which reading is a real
            // card, and the whole name wins when both are. "4 Lightning Bolt" means four bolts
            // because no card is called that; "1996 World Champion" means one card because one is.
            if (entry.NameIfCountIsPartOfIt is { } wholeName && Resolve(wholeName, entry.SetCode) is not null)
            {
                entry = entry with { Count = 1, Name = wholeName, NameIfCountIsPartOfIt = null };
            }

            var card = Resolve(entry.Name, entry.SetCode);

            if (card is null)
            {
                unresolved.Add(entry);

                continue;
            }

            resolved.Add(new ResolvedCard(
                card.ScryfallId,
                card.Name,
                card.SetCode,
                card.SetName,
                entry.Foil,
                entry.IsCommander,
                entry.Count,
                card.Images?.Small));
        }

        return new ImportResult(resolved, unresolved, [.. parsed.Errors]);

        static string Key(string name, string? setCode) => $"{name}\u001f{setCode}";
    }

    /// <summary>The collection if it exists and belongs to the caller, else null.</summary>
    private Task<Collection?> Owned(int id, CancellationToken ct) =>
        db.Collections.FirstOrDefaultAsync(c => c.CollectionId == id && c.UserId == User.UserId(), ct);

    private async Task<(int Distinct, int Total)> Counts(int id, CancellationToken ct)
    {
        var rows = await db.CollectionCards
            .Where(c => c.CollectionId == id)
            .Select(c => c.Count)
            .ToListAsync(ct);

        return (rows.Count, rows.Sum());
    }

    private static CollectionSummary Summarize(Collection collection, int distinct, int total) =>
        new(
            collection.CollectionId,
            collection.Name,
            collection.IsPrivate,
            distinct,
            total,
            collection.Views,
            collection.CreatedUtc,
            collection.UpdatedUtc);

    private static CollectionView Describe(Collection collection, bool mine) =>
        new(
            collection.CollectionId,
            collection.Name,
            // ⚠ Markdown source, never HTML. The client renders it to elements; nothing here or in
            // the database has ever held markup for this field.
            collection.Description,
            collection.IsPrivate,
            mine,
            collection.User?.DisplayName,
            collection.Views,
            collection.CreatedUtc,
            collection.UpdatedUtc,
            [.. collection.Cards
                .OrderBy(card => card.Name, StringComparer.OrdinalIgnoreCase)
                .Select(card => new CollectionCardView(
                    card.Id,
                    card.ScryfallId,
                    card.Name,
                    card.SetCode,
                    card.SetName,
                    card.Foil,
                    card.IsCommander,
                    card.Count))]);
}

public sealed record CollectionSummary(
    int Id,
    string Name,
    bool IsPrivate,
    int DistinctCards,
    int TotalCards,
    int Views,
    DateTimeOffset CreatedUtc,
    DateTimeOffset UpdatedUtc);

/// <param name="Description">Markdown source. The client renders it; it is never HTML.</param>
/// <param name="Mine">Whether the caller owns it, so the client knows to offer editing.</param>
public sealed record CollectionView(
    int Id,
    string Name,
    string? Description,
    bool IsPrivate,
    bool Mine,
    string? OwnerDisplayName,
    int Views,
    DateTimeOffset CreatedUtc,
    DateTimeOffset UpdatedUtc,
    IReadOnlyList<CollectionCardView> Cards);

public sealed record CollectionCardView(
    long Id,
    string? ScryfallId,
    string Name,
    string? SetCode,
    string? SetName,
    bool Foil,
    bool IsCommander,
    int Count);

public sealed record CollectionRequest(
    [Required][StringLength(120, MinimumLength = 1)] string Name,
    [StringLength(10_000)] string? Description,
    bool IsPrivate);

public sealed record CollectionCardsRequest(IReadOnlyList<CollectionCardInput> Cards)
{
    public IReadOnlyList<CollectionCardInput> Cards { get; init; } = Cards ?? [];
}

public sealed record CollectionCardInput(
    string? ScryfallId,
    [Required][StringLength(200, MinimumLength = 1)] string Name,
    string? SetCode,
    string? SetName,
    bool Foil,
    bool IsCommander,
    int Count);

public sealed record ImportRequest([StringLength(500_000)] string? RawList);

/// <param name="Unresolved">Parsed fine, but Scryfall knows no such card.</param>
/// <param name="Errors">Lines that did not parse at all, with their line numbers.</param>
public sealed record ImportResult(
    IReadOnlyList<ResolvedCard> Resolved,
    IReadOnlyList<CardListEntry> Unresolved,
    IReadOnlyList<CardListLineError> Errors);

public sealed record ResolvedCard(
    string ScryfallId,
    string Name,
    string SetCode,
    string SetName,
    bool Foil,
    bool IsCommander,
    int Count,
    string? ImageUri);
