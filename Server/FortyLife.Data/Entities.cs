using System.Diagnostics.CodeAnalysis;

namespace FortyLife.Data;

public sealed class User
{
    public int Id { get; set; }

    /// <summary>Stored lower-cased.</summary>
    public required string Email { get; set; }

    /// <summary>Argon2id, salt embedded.</summary>
    public required string PasswordHash { get; set; }

    public required string DisplayName { get; set; }

    public string? AboutMe { get; set; }

    /// <summary>Null until the address is confirmed.</summary>
    public DateTimeOffset? EmailConfirmedUtc { get; set; }

    public bool IsProfilePrivate { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset? LockoutEndUtc { get; set; }

    public int FailedLoginCount { get; set; }

    /// <summary>Bumped on a password change, which invalidates outstanding sessions.</summary>
    public required string SecurityStamp { get; set; }

    public ICollection<Collection> Collections { get; } = [];

    public ICollection<Deck> Decks { get; } = [];
}

[SuppressMessage(
    "Naming",
    "CA1711:Identifiers should not have incorrect suffix",
    Justification = "The product's own noun for a card collection, as distinct from a deck.")]
public sealed class Collection
{
    public int CollectionId { get; set; }

    public int UserId { get; set; }

    public User? User { get; set; }

    public required string Name { get; set; }

    /// <summary>Markdown source. Rendered by the client, never stored as HTML.</summary>
    public string? Description { get; set; }

    public bool IsPrivate { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }

    public int Views { get; set; }

    public ICollection<CollectionCard> Cards { get; } = [];
}

public sealed class CollectionCard
{
    public long Id { get; set; }

    public int CollectionId { get; set; }

    public Collection? Collection { get; set; }

    /// <summary>The printing. Null when the name matched none.</summary>
    public string? ScryfallId { get; set; }

    /// <summary>Denormalized for display and export; refreshed on write.</summary>
    public required string Name { get; set; }

    public string? SetCode { get; set; }

    public string? SetName { get; set; }

    public bool Foil { get; set; }

    public bool IsCommander { get; set; }

    public int Count { get; set; }

    public DateTimeOffset AddedUtc { get; set; }
}

/// <summary>A refresh token as <c>Pluperfect.Jwt</c>'s store records it. Only the hash is kept.</summary>
public sealed class RefreshTokenRecord
{
    public long Id { get; set; }

    /// <summary>A string because the library's contract is; holds <see cref="User.Id"/>.</summary>
    public required string SubjectId { get; set; }

    /// <summary>Carried so a refresh rebuilds claims without a second lookup.</summary>
    public required string SubjectName { get; set; }

    /// <summary>Lower-case hex, 64 characters, from <c>RefreshTokens.Hash</c>.</summary>
    public required string TokenHash { get; set; }

    public DateTimeOffset IssuedUtc { get; set; }

    public DateTimeOffset ExpiresUtc { get; set; }

    public string? IssuedForIp { get; set; }

    public bool Persistent { get; set; }

    public DateTimeOffset? RevokedUtc { get; set; }

    public string? RevokedReason { get; set; }

    /// <summary>Set on rotation. Revoked with a successor was consumed; without one, killed.</summary>
    public string? ReplacedByHash { get; set; }
}

/// <summary>
/// Where a card sits in a deck.
/// </summary>
/// <remarks>
/// ⚠ Mirrored member for member and value for value by <c>Client/src/components/deck.ts</c>'s
/// <c>DeckZone</c>. The ordinal crosses the wire, so a reorder in one copy and not the other silently
/// moves every card one zone over.
/// </remarks>
public enum DeckZone
{
    Main = 0,
    Sideboard = 1,
    Commander = 2,
    Maybeboard = 3,
}

/// <summary>
/// The formats a deck can be built for.
/// </summary>
/// <remarks>
/// ⚠ Commander is first because Forty Life is a Commander site; this order is the product's, and the
/// old <c>FortyLife.DataAccess.UserAccount.DeckFormat</c> began the same way. ⚠ Mirrored member for
/// member and value for value by <c>Client/src/components/deck.ts</c>'s <c>DeckFormat</c>.
/// </remarks>
public enum DeckFormat
{
    Commander = 0,
    DuelCommander = 1,
    Standard = 2,
    Modern = 3,
    Legacy = 4,
    Vintage = 5,
    Frontier = 6,
    Pauper = 7,
    Penny = 8,
    OldSchool = 9,
    Future = 10,
}

/// <summary>
/// A deck. Its own table rather than a <see cref="Collection"/> subclass, so a query for collections
/// never returns decks.
/// </summary>
public sealed class Deck
{
    public int DeckId { get; set; }

    public int UserId { get; set; }

    public User? User { get; set; }

    public required string Name { get; set; }

    /// <summary>Markdown source. Rendered by the client, never stored as HTML.</summary>
    public string? Description { get; set; }

    public DeckFormat Format { get; set; }

    public bool IsPrivate { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }

    public int Views { get; set; }

    public ICollection<DeckCard> Cards { get; } = [];
}

/// <summary>
/// One card in a deck, in one zone.
/// </summary>
/// <remarks>
/// ⚠ The same card may appear in more than one zone, so the natural key is deck, card, zone, and
/// finish rather than deck and card.
/// </remarks>
public sealed class DeckCard
{
    public long Id { get; set; }

    public int DeckId { get; set; }

    public Deck? Deck { get; set; }

    public DeckZone Zone { get; set; }

    /// <summary>The printing. Null when the name matched none.</summary>
    public string? ScryfallId { get; set; }

    /// <summary>Denormalized for display and export; refreshed on write.</summary>
    public required string Name { get; set; }

    public string? SetCode { get; set; }

    public string? SetName { get; set; }

    public bool Foil { get; set; }

    public int Count { get; set; }

    /// <summary>Scryfall's type line, kept so statistics and legality need no second lookup.</summary>
    public string? TypeLine { get; set; }

    /// <summary>Scryfall's mana value, kept for the curve.</summary>
    public double Cmc { get; set; }

    /// <summary>Scryfall's colors, as a compact "WUBRG" subset. Empty means colorless.</summary>
    public string? Colors { get; set; }

    public DateTimeOffset AddedUtc { get; set; }
}
