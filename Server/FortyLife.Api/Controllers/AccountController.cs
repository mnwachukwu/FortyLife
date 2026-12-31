using System.ComponentModel.DataAnnotations;
using FortyLife.Api.Auth;
using FortyLife.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FortyLife.Api.Controllers;

/// <summary>
/// The signed-in user's own profile. Separate from <c>/auth</c>, which is about sessions rather than
/// about the person.
/// </summary>
[ApiController]
[Route("account")]
public sealed class AccountController(FortyLifeDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<AccountView>> Mine(CancellationToken ct)
    {
        if (await db.Users.FirstOrDefaultAsync(u => u.Id == User.UserId(), ct) is not { } user)
        {
            return NotFound();
        }

        // The maybeboard is not part of a deck, so it is not part of a deck's size here either —
        // the same rule DecksController reports by.
        // ⚠ Ordered and taken before the projection, not after. Each projection carries a subquery
        // for the card count, and EF cannot translate an ordering by a property of a constructed
        // object that holds one — it throws rather than falling back to the client.
        var decks = await db.Decks
            .Where(deck => deck.UserId == user.Id)
            .OrderByDescending(deck => deck.UpdatedUtc)
            .Take(RecentShown)
            .Select(deck => new AccountDeckView(
                deck.DeckId,
                deck.Name,
                (int)deck.Format,
                deck.IsPrivate,
                deck.Cards.Where(card => card.Zone != DeckZone.Maybeboard).Sum(card => (int?)card.Count) ?? 0,
                deck.UpdatedUtc))
            .ToListAsync(ct);

        var collections = await db.Collections
            .Where(collection => collection.UserId == user.Id)
            .OrderByDescending(collection => collection.UpdatedUtc)
            .Take(RecentShown)
            .Select(collection => new AccountCollectionView(
                collection.CollectionId,
                collection.Name,
                collection.IsPrivate,
                collection.Cards.Sum(card => (int?)card.Count) ?? 0,
                collection.UpdatedUtc))
            .ToListAsync(ct);

        return new AccountView(
            user.Id,
            user.Email,
            user.DisplayName,
            user.AboutMe,
            user.CreatedUtc,
            user.EmailConfirmedUtc is not null,
            await db.Decks.CountAsync(deck => deck.UserId == user.Id, ct),
            await db.Collections.CountAsync(collection => collection.UserId == user.Id, ct),
            decks,
            collections);
    }

    /// <summary>Changes the display name and the About Me text. Neither is unique.</summary>
    [HttpPut]
    public async Task<ActionResult<AccountView>> Update(
        [FromBody] AccountInput request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await db.Users.FirstOrDefaultAsync(u => u.Id == User.UserId(), ct) is not { } user)
        {
            return NotFound();
        }

        user.DisplayName = request.DisplayName.Trim();
        // Empty is stored as null, so "has nothing to say" is one state rather than two.
        user.AboutMe = string.IsNullOrWhiteSpace(request.AboutMe) ? null : request.AboutMe;
        await db.SaveChangesAsync(ct);

        return await Mine(ct);
    }

    /// <summary>
    /// How many of each list the page shows before linking to the rest. The old Manage view showed
    /// ten collections and then "See All Collections".
    /// </summary>
    private const int RecentShown = 10;

}

/// <param name="AboutMe">Markdown source. Rendered by the client, never stored as HTML.</param>
public sealed record AccountView(
    int Id,
    string Email,
    string DisplayName,
    string? AboutMe,
    DateTimeOffset CreatedUtc,
    bool EmailConfirmed,
    int DeckCount,
    int CollectionCount,
    IReadOnlyList<AccountDeckView> RecentDecks,
    IReadOnlyList<AccountCollectionView> RecentCollections);

public sealed record AccountDeckView(
    int Id,
    string Name,
    int Format,
    bool IsPrivate,
    int Size,
    DateTimeOffset UpdatedUtc);

public sealed record AccountCollectionView(
    int Id,
    string Name,
    bool IsPrivate,
    int TotalCards,
    DateTimeOffset UpdatedUtc);

public sealed record AccountInput(
    [Required][StringLength(64, MinimumLength = 2)] string DisplayName,
    [StringLength(4000)] string? AboutMe);
