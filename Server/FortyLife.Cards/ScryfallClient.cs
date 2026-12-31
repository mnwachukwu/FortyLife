using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace FortyLife.Cards;

/// <summary>Scryfall refused, or could not be reached.</summary>
public sealed class ScryfallException : Exception
{
    public ScryfallException()
    {
    }

    public ScryfallException(string message)
        : base(message)
    {
    }

    public ScryfallException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }

    public HttpStatusCode? Status { get; init; }

    /// <summary>True when Scryfall said the card does not exist, rather than refusing the request.</summary>
    public bool NotFound => Status == HttpStatusCode.NotFound;
}

/// <summary>Scryfall over HTTP. A failure is raised, never returned as an empty result.</summary>
public sealed partial class ScryfallClient(HttpClient http, ILogger<ScryfallClient> logger)
{
    /// <summary>Scryfall's own cap on one /cards/collection request.</summary>
    public const int MaxIdentifiersPerRequest = 75;

    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
    };

    public async Task<Card> GetByNameAsync(string name, string? setCode, CancellationToken ct)
    {
        var query = setCode is null
            ? $"cards/named?exact={Uri.EscapeDataString(name)}"
            : $"cards/named?exact={Uri.EscapeDataString(name)}&set={Uri.EscapeDataString(setCode)}";

        return CardMapping.ToCard(await GetAsync<ScryfallCard>(query, ct));
    }

    public async Task<Card> GetByIdAsync(string scryfallId, CancellationToken ct) =>
        CardMapping.ToCard(await GetAsync<ScryfallCard>($"cards/{Uri.EscapeDataString(scryfallId)}", ct));

    public async Task<CardPage> SearchAsync(string query, int page, string? order, CancellationToken ct)
    {
        var path =
            $"cards/search?q={Uri.EscapeDataString(query)}&page={page.ToString(CultureInfo.InvariantCulture)}";

        if (!string.IsNullOrEmpty(order))
        {
            // Scryfall's own direction for each sort already matches what the old site wanted —
            // rarity runs mythic first — so dir is left off.
            path += $"&order={Uri.EscapeDataString(order)}";
        }

        // A search that matches nothing is a 404 here, which is an answer rather than a failure.
        ScryfallList<ScryfallCard> result;
        try
        {
            result = await GetAsync<ScryfallList<ScryfallCard>>(path, ct);
        }
        catch (ScryfallException ex) when (ex.NotFound)
        {
            return new CardPage([], 0, false);
        }

        return new CardPage(
            (result.Data ?? []).Select(CardMapping.ToCard).ToList(),
            result.TotalCards,
            result.HasMore);
    }

    /// <summary>
    /// Looks up many printings in one request, 75 at a time.
    /// </summary>
    /// <returns>What was found, and the identifiers that matched nothing.</returns>
    public async Task<(IReadOnlyList<Card> Found, IReadOnlyList<CardIdentifier> Missing)> GetManyAsync(
        IReadOnlyList<CardIdentifier> identifiers,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(identifiers);

        if (identifiers.Count > MaxIdentifiersPerRequest)
        {
            throw new ArgumentException(
                $"Scryfall takes at most {MaxIdentifiersPerRequest} identifiers in one request; batch before calling.",
                nameof(identifiers));
        }

        var body = new
        {
            identifiers = identifiers
                .Select(id => id.SetCode is null
                    ? (object)new { name = id.Name }
                    : new { name = id.Name, set = id.SetCode })
                .ToList(),
        };

        using var response = await http.PostAsJsonAsync("cards/collection", body, Json, ct);
        var result = await ReadAsync<ScryfallCollectionResult>(response, "cards/collection", ct);

        var missing = (result.NotFound ?? [])
            .Select(id => new CardIdentifier(id.Name ?? "", id.Set))
            .ToList();

        return ((result.Data ?? []).Select(CardMapping.ToCard).ToList(), missing);
    }

    public async Task<IReadOnlyList<CardSet>> GetSetsAsync(CancellationToken ct)
    {
        var result = await GetAsync<ScryfallList<ScryfallSet>>("sets", ct);

        return (result.Data ?? []).Select(CardMapping.ToSet).ToList();
    }

    public async Task<CardSet> GetSetAsync(string code, CancellationToken ct) =>
        CardMapping.ToSet(await GetAsync<ScryfallSet>($"sets/{Uri.EscapeDataString(code)}", ct));

    public async Task<IReadOnlyList<CardRuling>> GetRulingsAsync(string scryfallId, CancellationToken ct)
    {
        var result = await GetAsync<ScryfallList<ScryfallRuling>>(
            $"cards/{Uri.EscapeDataString(scryfallId)}/rulings", ct);

        return (result.Data ?? []).Select(CardMapping.ToRuling).ToList();
    }

    /// <summary>
    /// Every printing of a name, newest first. ⚠ <c>!"name"</c> is an exact match, so a name that is
    /// a prefix of another does not drag the other one in, and <c>unique=prints</c> is what makes
    /// Scryfall answer with each printing rather than one card.
    /// </summary>
    public async Task<IReadOnlyList<Card>> GetPrintingsAsync(string name, CancellationToken ct)
    {
        var query = Uri.EscapeDataString($"!\"{name}\"");
        var result = await GetAsync<ScryfallList<ScryfallCard>>(
            $"cards/search?q={query}&unique=prints&order=released", ct);

        return (result.Data ?? []).Select(CardMapping.ToCard).ToList();
    }

    private async Task<T> GetAsync<T>(string path, CancellationToken ct)
    {
        using var response = await http.GetAsync(path, ct);
        return await ReadAsync<T>(response, path, ct);
    }

    private async Task<T> ReadAsync<T>(HttpResponseMessage response, string path, CancellationToken ct)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw await FailureAsync(response, path, ct);
        }

        var body = await response.Content.ReadFromJsonAsync<T>(Json, ct);

        return body ?? throw new ScryfallException($"Scryfall returned an empty body for {path}.")
        {
            Status = response.StatusCode,
        };
    }

    private async Task<ScryfallException> FailureAsync(
        HttpResponseMessage response,
        string path,
        CancellationToken ct)
    {
        // Scryfall states the reason in the body, including which header is missing.
        string detail;
        try
        {
            var error = await response.Content.ReadFromJsonAsync<ScryfallError>(Json, ct);
            detail = string.IsNullOrWhiteSpace(error?.Details) ? "no detail given" : error.Details;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            detail = await response.Content.ReadAsStringAsync(ct);
        }

        Refused(logger, (int)response.StatusCode, path, detail);

        return new ScryfallException($"Scryfall answered {(int)response.StatusCode} for {path}: {detail}")
        {
            Status = response.StatusCode,
        };
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Scryfall answered {Status} for {Path}: {Detail}")]
    private static partial void Refused(ILogger logger, int status, string path, string detail);
}

internal sealed record ScryfallCollectionResult
{
    public IReadOnlyList<ScryfallCard>? Data { get; init; }

    public IReadOnlyList<ScryfallIdentifier>? NotFound { get; init; }
}

internal sealed record ScryfallIdentifier
{
    public string? Name { get; init; }

    public string? Set { get; init; }
}
