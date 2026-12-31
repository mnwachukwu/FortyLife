using FortyLife.Cards;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FortyLife.Api.Controllers;

[ApiController]
[Route("prices")]
[AllowAnonymous]
public sealed class PricesController(IPriceSource prices) : ControllerBase
{
    /// <summary>
    /// Prices for TCGplayer product ids, which arrive on each printing from Scryfall. There is no
    /// lookup by card name: a name does not identify a printing.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<PriceLookup>> Post(
        [FromBody] PriceRequest request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.TcgPlayerIds.Count == 0)
        {
            return new PriceLookup([], []);
        }

        if (request.TcgPlayerIds.Count > MaxProducts)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Too many products",
                Detail = $"Ask for at most {MaxProducts} products at once.",
            });
        }

        return await prices.GetPricesAsync(request.TcgPlayerIds, ct);
    }

    private const int MaxProducts = 500;
}

public sealed record PriceRequest(IReadOnlyList<int> TcgPlayerIds)
{
    public IReadOnlyList<int> TcgPlayerIds { get; init; } = TcgPlayerIds ?? [];
}
