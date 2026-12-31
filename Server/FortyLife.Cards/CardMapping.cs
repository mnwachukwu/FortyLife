namespace FortyLife.Cards;

internal static class CardMapping
{
    public static Card ToCard(ScryfallCard card) => new(
        card.Id,
        card.Name,
        card.Set,
        card.SetName,
        card.CollectorNumber,
        card.Rarity,
        card.ManaCost ?? "",
        card.Cmc,
        card.TypeLine,
        card.OracleText ?? "",
        card.Colors ?? [],
        card.ColorIdentity ?? [],
        card.Legalities ?? new Dictionary<string, string>(),
        (card.CardFaces ?? []).Select(ToFace).ToList(),
        ToImages(card.ImageUris),
        card.TcgplayerId,
        card.ReleasedAt,
        card.FlavorText ?? "",
        card.Power,
        card.Toughness,
        card.Loyalty,
        card.Artist,
        card.Reserved);

    public static CardSet ToSet(ScryfallSet set) => new(
        set.Code,
        set.Name,
        set.SetType,
        set.CardCount,
        set.ReleasedAt,
        set.IconSvgUri);

    private static CardFace ToFace(ScryfallCardFace face) => new(
        face.Name,
        face.ManaCost ?? "",
        face.TypeLine,
        face.OracleText ?? "",
        face.Colors ?? [],
        ToImages(face.ImageUris),
        face.FlavorText ?? "",
        face.Power,
        face.Toughness,
        face.Loyalty,
        face.Artist);

    public static CardRuling ToRuling(ScryfallRuling ruling) =>
        new(ruling.Source, ruling.PublishedAt, ruling.Comment);

    private static CardImages? ToImages(ScryfallImageUris? uris) =>
        uris is null ? null : new CardImages(uris.Small, uris.Normal, uris.Large, uris.ArtCrop);
}
