using FortyLife.Cards;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace FortyLife.Api.Infrastructure;

/// <summary>Separates "no keys are set" from "TCGplayer is down", which look alike as a 500.</summary>
public sealed partial class TcgPlayerExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<TcgPlayerExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        if (exception is not TcgPlayerException tcgPlayer)
        {
            return false;
        }

        var (status, title, detail) = tcgPlayer.NotConfigured
            ? (StatusCodes.Status503ServiceUnavailable,
                "Pricing is unavailable",
                "This installation has no TCGplayer keys, so prices cannot be fetched.")
            : (StatusCodes.Status502BadGateway,
                "TCGplayer could not be reached",
                tcgPlayer.Message);

        if (!tcgPlayer.NotConfigured)
        {
            Upstream(logger, tcgPlayer.Message);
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
                Detail = detail,
            },
        });
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "A price request failed upstream. {Reason}")]
    private static partial void Upstream(ILogger logger, string reason);
}
