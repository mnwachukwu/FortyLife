using System.Text.Json.Serialization;

namespace FortyLife.Cards;

/// <summary>Scryfall's own shapes. Bound by a snake_case naming policy, not by editing the payload.</summary>
internal sealed record ScryfallCard
{
    public string Id { get; init; } = "";

    public string Name { get; init; } = "";

    public string Set { get; init; } = "";

    public string SetName { get; init; } = "";

    public string CollectorNumber { get; init; } = "";

    public string Rarity { get; init; } = "";

    public string? ManaCost { get; init; }

    public double Cmc { get; init; }

    public string TypeLine { get; init; } = "";

    public string? OracleText { get; init; }

    public IReadOnlyList<string>? Colors { get; init; }

    public IReadOnlyList<string>? ColorIdentity { get; init; }

    public IReadOnlyDictionary<string, string>? Legalities { get; init; }

    public IReadOnlyList<ScryfallCardFace>? CardFaces { get; init; }

    public ScryfallImageUris? ImageUris { get; init; }

    public int? TcgplayerId { get; init; }

    public DateOnly? ReleasedAt { get; init; }
}

internal sealed record ScryfallCardFace
{
    public string Name { get; init; } = "";

    public string? ManaCost { get; init; }

    public string TypeLine { get; init; } = "";

    public string? OracleText { get; init; }

    public IReadOnlyList<string>? Colors { get; init; }

    public ScryfallImageUris? ImageUris { get; init; }
}

internal sealed record ScryfallImageUris
{
    public string? Small { get; init; }

    public string? Normal { get; init; }

    public string? Large { get; init; }

    public string? ArtCrop { get; init; }
}

internal sealed record ScryfallSet
{
    public string Code { get; init; } = "";

    public string Name { get; init; } = "";

    public string SetType { get; init; } = "";

    public int CardCount { get; init; }

    public DateOnly? ReleasedAt { get; init; }

    public string? IconSvgUri { get; init; }
}

internal sealed record ScryfallList<T>
{
    public IReadOnlyList<T>? Data { get; init; }

    public int TotalCards { get; init; }

    public bool HasMore { get; init; }

    public string? NextPage { get; init; }
}

/// <summary>Scryfall's error body, which says why a request was refused.</summary>
internal sealed record ScryfallError
{
    public int Status { get; init; }

    public string Code { get; init; } = "";

    public string Details { get; init; } = "";

    [JsonPropertyName("warnings")]
    public IReadOnlyList<string>? Warnings { get; init; }
}
