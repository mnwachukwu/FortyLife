using System.ComponentModel.DataAnnotations;
using FortyLife.Api.Auth;
using FortyLife.Application;
using FortyLife.Cards;
using FortyLife.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FortyLife.Api.Controllers;

[ApiController]
[Route("decks")]
public sealed class DecksController(FortyLifeDbContext db, ICardSource cards, TimeProvider time)
    : ControllerBase
{
    /// <summary>Enough for a hundred-card deck with a maybeboard, and far short of a denial attempt.</summary>
    private const int MaxCards = 2_000;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DeckSummary>>> Mine(CancellationToken ct)
    {
        var decks = await db.Decks
            .Where(d => d.UserId == User.UserId())
            .OrderByDescending(d => d.UpdatedUtc)
            .Select(d => new DeckSummary(
                d.DeckId,
                d.Name,
                (int)d.Format,
                d.IsPrivate,
                d.Cards.Where(c => c.Zone != DeckZone.Maybeboard).Sum(c => (int?)c.Count) ?? 0,
                d.Views,
                d.CreatedUtc,
                d.UpdatedUtc))
            .ToListAsync(ct);

        return decks;
    }

    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<ActionResult<DeckView>> ById(int id, CancellationToken ct)
    {
        var deck = await db.Decks
            .Include(d => d.User)
            .Include(d => d.Cards)
            .FirstOrDefaultAsync(d => d.DeckId == id, ct);

        if (deck is null)
        {
            return NotFound();
        }

        // ⚠ A private deck somebody else asks for answers 404, not 403: a 403 confirms it exists,
        // which is the thing being kept private.
        var mine = User.Identity?.IsAuthenticated == true && deck.UserId == User.UserId();

        if (deck.IsPrivate && !mine)
        {
            return NotFound();
        }

        // Counted for visitors only, so opening your own deck does not inflate it.
        if (!mine)
        {
            await db.Decks.Where(d => d.DeckId == id)
                .ExecuteUpdateAsync(set => set.SetProperty(d => d.Views, d => d.Views + 1), ct);
        }

        return Describe(deck, mine);
    }

    [HttpPost]
    public async Task<ActionResult<DeckSummary>> Create(
        [FromBody] DeckInput request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!Enum.IsDefined((DeckFormat)request.Format))
        {
            return FormatProblem();
        }

        var now = time.GetUtcNow();
        var deck = new Deck
        {
            UserId = User.UserId(),
            Name = request.Name.Trim(),
            Description = request.Description,
            Format = (DeckFormat)request.Format,
            IsPrivate = request.IsPrivate,
            CreatedUtc = now,
            UpdatedUtc = now,
        };

        db.Decks.Add(deck);
        await db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(ById), new { id = deck.DeckId }, Summarize(deck, 0));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<DeckSummary>> Update(
        int id,
        [FromBody] DeckInput request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!Enum.IsDefined((DeckFormat)request.Format))
        {
            return FormatProblem();
        }

        if (await Owned(id, ct) is not { } deck)
        {
            return NotFound();
        }

        deck.Name = request.Name.Trim();
        deck.Description = request.Description;
        deck.Format = (DeckFormat)request.Format;
        deck.IsPrivate = request.IsPrivate;
        deck.UpdatedUtc = time.GetUtcNow();
        await db.SaveChangesAsync(ct);

        return Summarize(deck, await CountedSize(id, ct));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        if (await Owned(id, ct) is not { } deck)
        {
            return NotFound();
        }

        db.Decks.Remove(deck);
        await db.SaveChangesAsync(ct);

        return NoContent();
    }

    /// <summary>
    /// Replaces the whole card list, every zone at once.
    /// </summary>
    /// <remarks>
    /// ⚠ One transaction: the delete and the insert commit together or not at all. A save is a
    /// replacement rather than a merge, because the client holds the authoritative list and a merge
    /// cannot express a removal — or a move between zones, which is a removal and an insert.
    /// </remarks>
    [HttpPut("{id:int}/cards")]
    public async Task<ActionResult<DeckView>> SaveCards(
        int id,
        [FromBody] DeckCardsInput request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Cards.Count > MaxCards)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Too many cards",
                Detail = $"A deck holds at most {MaxCards} rows.",
            });
        }

        if (request.Cards.Any(card => !Enum.IsDefined((DeckZone)card.Zone)))
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Unknown zone",
                Detail = "A card's zone must be 0 Main, 1 Sideboard, 2 Commander, or 3 Maybeboard.",
            });
        }

        if (await Owned(id, ct) is not { } deck)
        {
            return NotFound();
        }

        var now = time.GetUtcNow();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        await db.DeckCards.Where(c => c.DeckId == id).ExecuteDeleteAsync(ct);

        db.DeckCards.AddRange(request.Cards.Select(card => new DeckCard
        {
            DeckId = id,
            Zone = (DeckZone)card.Zone,
            ScryfallId = card.ScryfallId,
            Name = card.Name.Trim(),
            SetCode = card.SetCode,
            SetName = card.SetName,
            Foil = card.Foil,
            Count = card.Count < 1 ? 1 : card.Count,
            TypeLine = card.TypeLine,
            Cmc = card.Cmc,
            Colors = card.Colors,
            AddedUtc = now,
        }));

        deck.UpdatedUtc = now;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        await db.Entry(deck).Collection(d => d.Cards).LoadAsync(ct);

        return Describe(deck, true);
    }

    /// <summary>
    /// Whether the deck is legal for its format.
    /// </summary>
    /// <remarks>
    /// ⚠ The printings are fetched rather than read off the stored rows, because legality is not a
    /// property of the deck: a card legal when it was added is illegal the day it is banned. A card
    /// whose name never resolved has no legalities and is checked on its size and copies alone.
    /// </remarks>
    [HttpGet("{id:int}/legality")]
    [AllowAnonymous]
    public async Task<ActionResult<DeckLegalityView>> Legality(int id, CancellationToken ct)
    {
        var deck = await db.Decks
            .Include(d => d.Cards)
            .FirstOrDefaultAsync(d => d.DeckId == id, ct);

        if (deck is null)
        {
            return NotFound();
        }

        var mine = User.Identity?.IsAuthenticated == true && deck.UserId == User.UserId();

        if (deck.IsPrivate && !mine)
        {
            return NotFound();
        }

        // By name and set, as the collection import does — ICardSource identifies a printing that
        // way and there is no by-id batch. Deduplicated because a card may sit in two zones.
        var identifiers = deck.Cards
            .Select(card => new CardIdentifier(card.Name, card.SetCode))
            .DistinctBy(identifier => Key(identifier.Name, identifier.SetCode), StringComparer.OrdinalIgnoreCase)
            .ToList();

        var printings = identifiers.Count == 0
            ? []
            : (await cards.GetManyAsync(identifiers, ct)).Found;

        // Keyed by name and set so a row finds the printing it asked for, then by name alone for a
        // row that named no set. Scryfall matches a name case-insensitively, so the key does too.
        var byNameAndSet = new Dictionary<string, Card>(StringComparer.OrdinalIgnoreCase);
        var byName = new Dictionary<string, Card>(StringComparer.OrdinalIgnoreCase);

        foreach (var printing in printings)
        {
            byNameAndSet[Key(printing.Name, printing.SetCode)] = printing;
            byName.TryAdd(printing.Name, printing);
        }

        var facts = deck.Cards.Select(card =>
        {
            if (!byNameAndSet.TryGetValue(Key(card.Name, card.SetCode), out var printing))
            {
                byName.TryGetValue(card.Name, out printing);
            }

            return new LegalityCard(
                (int)card.Zone,
                card.Name,
                printing?.TypeLine ?? card.TypeLine ?? "",
                // Joined across faces so a back face's "can be your commander" counts.
                printing is null
                    ? ""
                    : string.Join(' ', new[] { printing.OracleText }
                        .Concat(printing.Faces.Select(face => face.OracleText))),
                card.Count,
                printing?.Legalities ?? new Dictionary<string, string>());
        }).ToList();

        var violations = DeckLegality.Check((int)deck.Format, facts);
        var rules = DeckLegality.RulesFor((int)deck.Format);

        return new DeckLegalityView(
            violations.Count == 0,
            rules.Name,
            violations.Select(v => new DeckViolationView(v.CardName, v.Reason)).ToList());
    }

    /// <summary>The formats a deck can take, in the product's order. Commander first.</summary>
    [HttpGet("/deck-formats")]
    [AllowAnonymous]
    public ActionResult<IReadOnlyList<DeckFormatView>> Formats() =>
        new ActionResult<IReadOnlyList<DeckFormatView>>(DeckLegality.AllFormats
            .Select((rules, value) => new DeckFormatView(
                value,
                rules.Name,
                rules.MinimumSize,
                rules.ExactSize,
                rules.CopyLimit,
                rules.SideboardLimit,
                rules.HasCommander))
            .ToList());

    private static string Key(string name, string? setCode) => $"{name}\u001f{setCode ?? ""}";

    private static BadRequestObjectResult FormatProblem() =>
        new(new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Unknown format",
            Detail = "That is not one of the formats /deck-formats lists.",
        });

    private Task<Deck?> Owned(int id, CancellationToken ct) =>
        db.Decks.FirstOrDefaultAsync(d => d.DeckId == id && d.UserId == User.UserId(), ct);

    private async Task<int> CountedSize(int id, CancellationToken ct) =>
        await db.DeckCards
            .Where(c => c.DeckId == id && c.Zone != DeckZone.Maybeboard)
            .SumAsync(c => (int?)c.Count, ct) ?? 0;

    private static DeckSummary Summarize(Deck deck, int size) => new(
        deck.DeckId,
        deck.Name,
        (int)deck.Format,
        deck.IsPrivate,
        size,
        deck.Views,
        deck.CreatedUtc,
        deck.UpdatedUtc);

    private static DeckView Describe(Deck deck, bool mine) => new(
        deck.DeckId,
        deck.Name,
        deck.Description,
        (int)deck.Format,
        deck.IsPrivate,
        mine,
        deck.User?.DisplayName,
        deck.Views,
        deck.CreatedUtc,
        deck.UpdatedUtc,
        deck.Cards
            .OrderBy(card => card.Zone)
            .ThenBy(card => card.Name, StringComparer.OrdinalIgnoreCase)
            .Select(card => new DeckCardView(
                card.Id,
                (int)card.Zone,
                card.ScryfallId,
                card.Name,
                card.SetCode,
                card.SetName,
                card.Foil,
                card.Count,
                card.TypeLine,
                card.Cmc,
                card.Colors))
            .ToList());
}

public sealed record DeckInput(
    [Required][StringLength(120, MinimumLength = 1)] string Name,
    [StringLength(8000)] string? Description,
    int Format,
    bool IsPrivate);

/// <param name="Size">Main deck plus command zone. The maybeboard is never counted.</param>
public sealed record DeckSummary(
    int Id,
    string Name,
    int Format,
    bool IsPrivate,
    int Size,
    int Views,
    DateTimeOffset CreatedUtc,
    DateTimeOffset UpdatedUtc);

public sealed record DeckCardView(
    long Id,
    int Zone,
    string? ScryfallId,
    string Name,
    string? SetCode,
    string? SetName,
    bool Foil,
    int Count,
    string? TypeLine,
    double Cmc,
    string? Colors);

/// <param name="Mine">Whether the caller owns it, so the page knows to offer editing.</param>
public sealed record DeckView(
    int Id,
    string Name,
    string? Description,
    int Format,
    bool IsPrivate,
    bool Mine,
    string? OwnerDisplayName,
    int Views,
    DateTimeOffset CreatedUtc,
    DateTimeOffset UpdatedUtc,
    IReadOnlyList<DeckCardView> Cards);

public sealed record DeckCardInput(
    int Zone,
    string? ScryfallId,
    [Required][StringLength(200, MinimumLength = 1)] string Name,
    string? SetCode,
    string? SetName,
    bool Foil,
    int Count,
    string? TypeLine,
    double Cmc,
    string? Colors);

public sealed record DeckCardsInput(IReadOnlyList<DeckCardInput> Cards)
{
    public IReadOnlyList<DeckCardInput> Cards { get; init; } = Cards ?? [];
}

public sealed record DeckViolationView(string CardName, string Reason);

public sealed record DeckLegalityView(
    bool IsLegal,
    string Format,
    IReadOnlyList<DeckViolationView> Violations);

/// <param name="ExactSize">Set where the deck must be exactly this size rather than at least it.</param>
public sealed record DeckFormatView(
    int Value,
    string Name,
    int MinimumSize,
    int? ExactSize,
    int CopyLimit,
    int SideboardLimit,
    bool HasCommander);
