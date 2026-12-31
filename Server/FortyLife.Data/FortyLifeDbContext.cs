using Microsoft.EntityFrameworkCore;

namespace FortyLife.Data;

public sealed class FortyLifeDbContext(DbContextOptions<FortyLifeDbContext> options) : DbContext(options)
{
    /// <summary>Pinned rather than detected, so a bad connection string fails usefully.</summary>
    public static readonly MySqlServerVersion ServerVersion = new(new Version(8, 4, 0));

    /// <summary>Exactly the length of <c>RefreshTokens.Hash</c>: lower-case hex of a SHA-256.</summary>
    private const int TokenHashLength = 64;

    /// <summary>
    /// A Scryfall id is a UUID in canonical form. ⚠ Not <c>IsFixedLength</c>: Pomelo 9.0.0 on EF Core
    /// 9.0.23 throws a NullReferenceException out of RelationalTypeMappingSource.FindCollectionMapping
    /// while building the relational model when these columns are fixed length.
    /// </summary>
    private const int ScryfallIdLength = 36;

    /// <summary>Long enough for a double-faced card's joined name.</summary>
    private const int CardNameLength = 200;

    private const int SetCodeLength = 10;

    public DbSet<User> Users => Set<User>();

    public DbSet<Collection> Collections => Set<Collection>();

    public DbSet<CollectionCard> CollectionCards => Set<CollectionCard>();

    public DbSet<Deck> Decks => Set<Deck>();

    public DbSet<DeckCard> DeckCards => Set<DeckCard>();

    public DbSet<RefreshTokenRecord> RefreshTokens => Set<RefreshTokenRecord>();

    public DbSet<CachedCard> CachedCards => Set<CachedCard>();

    public DbSet<CardLookup> CardLookups => Set<CardLookup>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>();
        configurationBuilder.Properties<DateTimeOffset?>().HaveConversion<NullableUtcDateTimeOffsetConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<User>(user =>
        {
            user.HasKey(u => u.Id);

            // The login key, so it is bounded and indexed.
            user.Property(u => u.Email).HasMaxLength(254).IsRequired();
            user.HasIndex(u => u.Email).IsUnique();

            user.Property(u => u.PasswordHash).HasMaxLength(255).IsRequired();
            user.Property(u => u.DisplayName).HasMaxLength(32).IsRequired();
            user.Property(u => u.AboutMe).HasMaxLength(4000);
            user.Property(u => u.SecurityStamp).HasMaxLength(36).IsRequired();
        });

        modelBuilder.Entity<Collection>(collection =>
        {
            collection.HasKey(c => c.CollectionId);

            collection.Property(c => c.Name).HasMaxLength(120).IsRequired();
            collection.Property(c => c.Description).HasMaxLength(8000);

            collection.HasOne(c => c.User)
                .WithMany(u => u.Collections)
                .HasForeignKey(c => c.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            collection.HasIndex(c => new { c.UserId, c.UpdatedUtc });
            collection.HasIndex(c => new { c.IsPrivate, c.UpdatedUtc });
        });

        modelBuilder.Entity<CollectionCard>(card =>
        {
            card.HasKey(c => c.Id);

            card.Property(c => c.ScryfallId).HasMaxLength(36);
            card.Property(c => c.Name).HasMaxLength(200).IsRequired();
            card.Property(c => c.SetCode).HasMaxLength(10);
            card.Property(c => c.SetName).HasMaxLength(120);

            card.HasOne(c => c.Collection)
                .WithMany(c => c.Cards)
                .HasForeignKey(c => c.CollectionId)
                .OnDelete(DeleteBehavior.Cascade);

            // No duplicate line, without a mutable key. NULLs are distinct, so unmatched cards coexist.
            card.HasIndex(c => new { c.CollectionId, c.ScryfallId, c.Foil }).IsUnique();
        });

        modelBuilder.Entity<Deck>(deck =>
        {
            deck.HasKey(d => d.DeckId);

            deck.Property(d => d.Name).HasMaxLength(120).IsRequired();
            deck.Property(d => d.Description).HasMaxLength(8000);
            // Stored as the number, which is why both copies of the enum must agree on the values.
            deck.Property(d => d.Format).HasConversion<int>();

            deck.HasOne(d => d.User)
                .WithMany(u => u.Decks)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            deck.HasIndex(d => new { d.UserId, d.UpdatedUtc });
            deck.HasIndex(d => new { d.IsPrivate, d.UpdatedUtc });
        });

        modelBuilder.Entity<DeckCard>(card =>
        {
            card.HasKey(c => c.Id);

            card.Property(c => c.Name).HasMaxLength(200).IsRequired();
            card.Property(c => c.ScryfallId).HasMaxLength(64);
            card.Property(c => c.SetCode).HasMaxLength(16);
            card.Property(c => c.SetName).HasMaxLength(200);
            card.Property(c => c.TypeLine).HasMaxLength(200);
            // A WUBRG subset, so five characters is the most it can hold.
            card.Property(c => c.Colors).HasMaxLength(8);
            card.Property(c => c.Zone).HasConversion<int>();

            card.HasOne(c => c.Deck)
                .WithMany(d => d.Cards)
                .HasForeignKey(c => c.DeckId)
                .OnDelete(DeleteBehavior.Cascade);

            card.HasIndex(c => new { c.DeckId, c.Zone });
        });

        modelBuilder.Entity<RefreshTokenRecord>(token =>
        {
            token.HasKey(t => t.Id);

            token.Property(t => t.SubjectId).HasMaxLength(64).IsRequired();
            token.Property(t => t.SubjectName).HasMaxLength(254).IsRequired();
            token.Property(t => t.TokenHash).HasMaxLength(TokenHashLength).IsFixedLength().IsRequired();
            token.Property(t => t.IssuedForIp).HasMaxLength(45);
            token.Property(t => t.RevokedReason).HasMaxLength(200);
            token.Property(t => t.ReplacedByHash).HasMaxLength(TokenHashLength).IsFixedLength();

            token.HasIndex(t => t.TokenHash).IsUnique();

            // RevokeAllAsync, and the sweep.
            token.HasIndex(t => t.SubjectId);
            token.HasIndex(t => t.ExpiresUtc);
        });

        modelBuilder.Entity<CachedCard>(card =>
        {
            card.HasKey(c => c.ScryfallId);

            card.Property(c => c.ScryfallId).HasMaxLength(ScryfallIdLength);
            card.Property(c => c.Name).HasMaxLength(CardNameLength).IsRequired();
            card.Property(c => c.SetCode).HasMaxLength(SetCodeLength).IsRequired();
            card.Property(c => c.Payload).HasColumnType("longtext").IsRequired();

            // The sweep of entries nothing has asked for in a long time.
            card.HasIndex(c => c.FetchedUtc);
        });

        modelBuilder.Entity<CardLookup>(lookup =>
        {
            lookup.HasKey(l => new { l.Name, l.SetCode });

            lookup.Property(l => l.Name).HasMaxLength(CardNameLength);
            lookup.Property(l => l.SetCode).HasMaxLength(SetCodeLength);
            lookup.Property(l => l.ScryfallId).HasMaxLength(ScryfallIdLength).IsRequired();

            lookup.HasIndex(l => l.ScryfallId);
        });
    }
}
