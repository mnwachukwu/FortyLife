using System.Diagnostics.CodeAnalysis;

namespace FortyLife.Data;

/// <summary>An account.</summary>
public sealed class User
{
    public int Id { get; set; }

    /// <summary>Stored lower-cased. The login key, so it is bounded and unique.</summary>
    public required string Email { get; set; }

    /// <summary>Argon2id, with the salt embedded in the value.</summary>
    public required string PasswordHash { get; set; }

    public required string DisplayName { get; set; }

    public string? AboutMe { get; set; }

    /// <summary>When the address was confirmed, or null while it has not been.</summary>
    /// <remarks>
    /// Replaces the old <c>ActivationKey</c>, which meant "not activated" when it held a value and
    /// "activated" when it held an empty string - a distinction three call sites got wrong.
    /// Activation links are Data Protection payloads and keep no row.
    /// </remarks>
    public DateTimeOffset? EmailConfirmedUtc { get; set; }

    public bool IsProfilePrivate { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset? LockoutEndUtc { get; set; }

    public int FailedLoginCount { get; set; }

    /// <summary>Bumped on a password change, which invalidates every outstanding session.</summary>
    public required string SecurityStamp { get; set; }

    public ICollection<Collection> Collections { get; } = [];
}

/// <summary>A named list of cards a user owns.</summary>
[SuppressMessage(
    "Naming",
    "CA1711:Identifiers should not have incorrect suffix",
    Justification = "Collection is the product's own noun for this - a card collection, as distinct " +
        "from a deck - and it is the word the site shows its users. It is not a suffix claiming to " +
        "be a collection type.")]
public sealed class Collection
{
    public int CollectionId { get; set; }

    public int UserId { get; set; }

    public User? User { get; set; }

    public required string Name { get; set; }

    /// <summary>Markdown source, stored exactly as written and rendered by the client.</summary>
    public string? Description { get; set; }

    public bool IsPrivate { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }

    public int Views { get; set; }

    public ICollection<CollectionCard> Cards { get; } = [];
}

/// <summary>One line of a collection.</summary>
/// <remarks>
/// The surrogate key is the point. The old table keyed on
/// <c>(CollectionId, Name, SetCode, Foil)</c> - a mutable card name - which is why saving had to
/// delete every row and re-insert, across two nested contexts with no transaction. A unique index
/// keeps the no-duplicate-line rule without making the key mutable, so a save is a diff.
/// </remarks>
public sealed class CollectionCard
{
    public long Id { get; set; }

    public int CollectionId { get; set; }

    public Collection? Collection { get; set; }

    /// <summary>The printing's identity. Null when the name could not be matched to one.</summary>
    public string? ScryfallId { get; set; }

    /// <summary>Denormalized for display and for the text export, refreshed on write.</summary>
    public required string Name { get; set; }

    public string? SetCode { get; set; }

    public string? SetName { get; set; }

    public bool Foil { get; set; }

    public bool IsCommander { get; set; }

    public int Count { get; set; }

    public DateTimeOffset AddedUtc { get; set; }
}

/// <summary>A refresh token, as <c>Pluperfect.Jwt</c>'s store records it.</summary>
/// <remarks>
/// ⚠ Only the hash is here. The raw token exists in the response to the client and nowhere else.
/// <para><see cref="SubjectId"/> is a string because the library's contract is a string; it holds
/// <see cref="User.Id"/> written out. <see cref="SubjectName"/> is carried so a refresh can rebuild
/// claims without a second lookup.</para>
/// </remarks>
public sealed class RefreshTokenRecord
{
    public long Id { get; set; }

    public required string SubjectId { get; set; }

    public required string SubjectName { get; set; }

    /// <summary>Lower-case hex, exactly 64 characters, from <c>RefreshTokens.Hash</c>.</summary>
    public required string TokenHash { get; set; }

    public DateTimeOffset IssuedUtc { get; set; }

    public DateTimeOffset ExpiresUtc { get; set; }

    public string? IssuedForIp { get; set; }

    public bool Persistent { get; set; }

    public DateTimeOffset? RevokedUtc { get; set; }

    public string? RevokedReason { get; set; }

    /// <summary>
    /// The token that replaced this one.
    /// </summary>
    /// <remarks>
    /// A revoked row with a successor was consumed legitimately; one without was killed. That
    /// distinction is the audit trail.
    /// </remarks>
    public string? ReplacedByHash { get; set; }
}
