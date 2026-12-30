using FortyLife.Cards;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace FortyLife.Api.Infrastructure;

/// <summary>Turns an upstream refusal into 404 or 502 rather than 500.</summary>
public sealed partial class ScryfallExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<ScryfallExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        if (exception is not ScryfallException scryfall)
        {
            return false;
        }

        var (status, title) = scryfall.NotFound
            ? (StatusCodes.Status404NotFound, "No such card")
            : (StatusCodes.Status502BadGateway, "Scryfall could not be reached");

        if (!scryfall.NotFound)
        {
            Upstream(logger, scryfall.Message);
        }

        httpContext.Response.StatusCode = status;

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = title,

                Detail = scryfall.Message,
            },
        });
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "A card request failed upstream. {Reason}")]
    private static partial void Upstream(ILogger logger, string reason);
}
