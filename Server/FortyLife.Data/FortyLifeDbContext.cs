using Microsoft.EntityFrameworkCore;

namespace FortyLife.Data;

public sealed class FortyLifeDbContext(DbContextOptions<FortyLifeDbContext> options) : DbContext(options)
{
    /// <summary>Pinned rather than detected, so a bad connection string fails with a useful message.</summary>
    public static readonly MySqlServerVersion ServerVersion = new(new Version(8, 4, 0));

    /// <summary>Exactly the length of <c>RefreshTokens.Hash</c>: lower-case hex of a SHA-256.</summary>
    private const int TokenHashLength = 64;

    public DbSet<User> Users => Set<User>();

    public DbSet<Collection> Collections => Set<Collection>();

    public DbSet<CollectionCard> CollectionCards => Set<CollectionCard>();

    public DbSet<RefreshTokenRecord> RefreshTokens => Set<RefreshTokenRecord>();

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

            // Bounded and unique, because it is the login key. The old column was nvarchar(max)
            // with no index, so every sign-in was a table scan.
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

            // The no-duplicate-line rule the old four-column primary key was enforcing, without a
            // mutable key. MySQL treats NULLs as distinct here, so unmatched cards coexist.
            card.HasIndex(c => new { c.CollectionId, c.ScryfallId, c.Foil }).IsUnique();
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

            // Redemption looks a token up by hash, so this index is on the hot path as well as
            // being the guarantee that one token has one row.
            token.HasIndex(t => t.TokenHash).IsUnique();

            // RevokeAllAsync, and the sweep.
            token.HasIndex(t => t.SubjectId);
            token.HasIndex(t => t.ExpiresUtc);
        });
    }
}
