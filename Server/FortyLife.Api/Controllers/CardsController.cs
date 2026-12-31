using System.ComponentModel.DataAnnotations;
using FortyLife.Cards;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FortyLife.Api.Controllers;

[ApiController]
[Route("cards")]
[AllowAnonymous]
public sealed class CardsController(ICardSource cards, IPriceSource prices) : ControllerBase
{
    [HttpGet("named")]
    public async Task<ActionResult<Card>> Named(
        [FromQuery][Required] string name,
        [FromQuery] string? set,
        CancellationToken ct) =>
        await cards.GetByNameAsync(name, set, ct);

    [HttpGet("{id}")]
    public async Task<ActionResult<Card>> ById(string id, CancellationToken ct) =>
        await cards.GetByIdAsync(id, ct);

    /// <summary>
    /// Scryfall's sorts, as the spoiler page offers them. ⚠ An allowlist rather than a pass-through:
    /// this value reaches Scryfall's own query string.
    /// </summary>
    private static readonly string[] Orders =
        ["set", "name", "cmc", "rarity", "color", "usd", "released", "artist"];

    [HttpGet("search")]
    public async Task<ActionResult<CardPage>> Search(
        [FromQuery][Required] string q,
        [FromQuery][Range(1, 1000)] int page,
        [FromQuery] string? order,
        CancellationToken ct)
    {
        if (order is not null && !Orders.Contains(order, StringComparer.Ordinal))
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Unknown sort",
                Detail = $"Sort by one of: {string.Join(", ", Orders)}.",
            });
        }

        return await cards.SearchAsync(q, page < 1 ? 1 : page, order, ct);
    }

    /// <summary>Looks many printings up at once, batched to Scryfall's limit.</summary>
    [HttpPost("collection")]
    public async Task<ActionResult<CardCollectionResponse>> Collection(
        [FromBody] CardCollectionRequest request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Identifiers.Count == 0)
        {
            return new CardCollectionResponse([], []);
        }

        if (request.Identifiers.Count > MaxIdentifiers)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Too many cards",
                Detail = $"Ask for at most {MaxIdentifiers} cards at once.",
            });
        }

        var (found, missing) = await cards.GetManyAsync(request.Identifiers, ct);

        return new CardCollectionResponse(found, missing);
    }

    /// <summary>
    /// Prices for one printing. The TCGplayer product id comes from Scryfall with the card, so no
    /// name search is involved. A printing TCGplayer does not carry answers 200 with no prices.
    /// </summary>
    [HttpGet("{id}/prices")]
    public async Task<ActionResult<CardPricesResponse>> Prices(string id, CancellationToken ct)
    {
        var card = await cards.GetByIdAsync(id, ct);

        if (card.TcgPlayerId is not > 0)
        {
            return new CardPricesResponse(card.ScryfallId, card.Name, card.SetCode, null, []);
        }

        var lookup = await prices.GetPricesAsync([card.TcgPlayerId.Value], ct);

        return new CardPricesResponse(
            card.ScryfallId,
            card.Name,
            card.SetCode,
            card.TcgPlayerId,
            lookup.Prices);
    }

    /// <summary>Wizards' and Scryfall's rulings for one printing, newest first as Scryfall returns them.</summary>
    [HttpGet("{id}/rulings")]
    public async Task<ActionResult<IReadOnlyList<CardRuling>>> Rulings(string id, CancellationToken ct) =>
        new ActionResult<IReadOnlyList<CardRuling>>(await cards.GetRulingsAsync(id, ct));

    /// <summary>
    /// Every printing of a card's name, newest first. The old site asked Scryfall for this while
    /// rendering the card detail; it is a separate request here so a slow answer cannot hold up the
    /// page. ⚠ The current printing is included and flagged, where the old dropdown left it out of
    /// the list and showed it on the button instead.
    /// </summary>
    [HttpGet("{id}/printings")]
    public async Task<ActionResult<IReadOnlyList<CardPrinting>>> Printings(string id, CancellationToken ct)
    {
        var card = await cards.GetByIdAsync(id, ct);
        var printings = await cards.GetPrintingsAsync(card.Name, ct);

        return new ActionResult<IReadOnlyList<CardPrinting>>(printings
            .Select(printing => new CardPrinting(
                printing.ScryfallId,
                printing.SetCode,
                printing.SetName,
                printing.CollectorNumber,
                printing.Rarity,
                printing.ReleasedAt,
                printing.ScryfallId == card.ScryfallId))
            .ToList());
    }

    /// <summary>Caps one client request at eight Scryfall requests.</summary>
    private const int MaxIdentifiers = ScryfallClient.MaxIdentifiersPerRequest * 8;
}

public sealed record CardCollectionRequest(IReadOnlyList<CardIdentifier> Identifiers)
{
    public IReadOnlyList<CardIdentifier> Identifiers { get; init; } = Identifiers ?? [];
}

/// <param name="TcgPlayerId">Absent when TCGplayer does not carry this printing.</param>
public sealed record CardPricesResponse(
    string ScryfallId,
    string Name,
    string SetCode,
    int? TcgPlayerId,
    IReadOnlyList<CardPrice> Prices);

/// <param name="IsCurrent">Whether this is the printing being looked at.</param>
public sealed record CardPrinting(
    string ScryfallId,
    string SetCode,
    string SetName,
    string CollectorNumber,
    string Rarity,
    DateOnly? ReleasedAt,
    bool IsCurrent);

public sealed record CardCollectionResponse(
    IReadOnlyList<Card> Found,
    IReadOnlyList<CardIdentifier> Missing);
