using FortyLife.Cards;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FortyLife.Api.Controllers;

/// <summary>
/// The sets the spoiler page picks from. Thin over <see cref="ICardSource"/>, which already caches
/// both calls.
/// </summary>
[ApiController]
[Route("sets")]
[AllowAnonymous]
public sealed class SetsController(ICardSource cards) : ControllerBase
{
    /// <summary>
    /// Every set, newest first.
    /// </summary>
    /// <remarks>
    /// ⚠ Newest first because the page exists for spoilers: the set somebody wants is almost always
    /// the one being previewed. Scryfall answers newest first already; the sort is here so the order
    /// does not depend on that.
    /// </remarks>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CardSet>>> All(CancellationToken ct)
    {
        var sets = await cards.GetSetsAsync(ct);

        return sets
            .OrderByDescending(set => set.ReleasedAt ?? DateOnly.MaxValue)
            .ThenBy(set => set.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    [HttpGet("{code}")]
    public async Task<ActionResult<CardSet>> ByCode(string code, CancellationToken ct) =>
        await cards.GetSetAsync(code, ct);
}
