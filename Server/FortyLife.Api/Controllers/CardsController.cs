using System.ComponentModel.DataAnnotations;
using FortyLife.Cards;
using Microsoft.AspNetCore.Mvc;

namespace FortyLife.Api.Controllers;

[ApiController]
[Route("cards")]
public sealed class CardsController(ScryfallClient scryfall) : ControllerBase
{
    [HttpGet("named")]
    public async Task<ActionResult<Card>> Named(
        [FromQuery][Required] string name,
        [FromQuery] string? set,
        CancellationToken ct) =>
        await scryfall.GetCardAsync(name, set, ct);

    [HttpGet("{id}")]
    public async Task<ActionResult<Card>> ById(string id, CancellationToken ct) =>
        await scryfall.GetCardAsync(id, ct);

    [HttpGet("search")]
    public async Task<ActionResult<CardPage>> Search(
        [FromQuery][Required] string q,
        [FromQuery][Range(1, 1000)] int page,
        CancellationToken ct) =>
        await scryfall.SearchAsync(q, page < 1 ? 1 : page, ct);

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

        var found = new List<Card>(request.Identifiers.Count);
        var missing = new List<CardIdentifier>();

        foreach (var batch in request.Identifiers.Chunk(ScryfallClient.MaxIdentifiersPerRequest))
        {
            var (cards, notFound) = await scryfall.GetManyAsync(batch, ct);
            found.AddRange(cards);
            missing.AddRange(notFound);
        }

        return new CardCollectionResponse(found, missing);
    }

    /// <summary>Caps one client request at eight Scryfall requests.</summary>
    private const int MaxIdentifiers = ScryfallClient.MaxIdentifiersPerRequest * 8;
}

public sealed record CardCollectionRequest(IReadOnlyList<CardIdentifier> Identifiers)
{
    public IReadOnlyList<CardIdentifier> Identifiers { get; init; } = Identifiers ?? [];
}

public sealed record CardCollectionResponse(
    IReadOnlyList<Card> Found,
    IReadOnlyList<CardIdentifier> Missing);
