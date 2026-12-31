using Microsoft.EntityFrameworkCore;
using Pluperfect.Jwt;

namespace FortyLife.Data;

/// <summary>
/// <see cref="IRefreshTokenStore"/> against the application's own context, after Scry's and
/// PokeStory's. ⚠ This one links a rotation by hash rather than by row id, because
/// <see cref="RefreshTokenRecord.ReplacedByHash"/> is a hash — so the replacement needs no id and
/// both rows save in one call.
/// </summary>
public sealed class DbRefreshTokenStore(FortyLifeDbContext db, TimeProvider time) : IRefreshTokenStore
{
    public async Task CreateAsync(
        string subjectId,
        string subjectName,
        string tokenHash,
        DateTimeOffset expiresAt,
        string? issuedForIp,
        bool persistent,
        CancellationToken cancellationToken)
    {
        db.RefreshTokens.Add(new RefreshTokenRecord
        {
            SubjectId = subjectId,
            SubjectName = subjectName,
            TokenHash = tokenHash,
            IssuedUtc = time.GetUtcNow(),
            ExpiresUtc = expiresAt,
            IssuedForIp = issuedForIp,
            Persistent = persistent,
        });

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// ⚠ One transaction: read, revoke, insert. Split across three calls, two concurrent refreshes
    /// interleave and either both succeed, defeating single-use, or both fail and sign a legitimate
    /// user out.
    /// </summary>
    public async Task<RefreshResult> RedeemAsync(
        string presentedHash,
        string replacementHash,
        DateTimeOffset replacementExpiresAt,
        string? issuedForIp,
        CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var record = await db.RefreshTokens
            .SingleOrDefaultAsync(t => t.TokenHash == presentedHash, cancellationToken);

        if (record is null)
        {
            return new RefreshResult(RefreshOutcome.Unknown, null, null, false);
        }

        if (record.RevokedUtc is not null)
        {
            // ⚠ Revoked here rather than by the caller, so a replay cannot go unhandled.
            await RevokeEveryTokenAsync(record.SubjectId, "Refresh token replayed.", now, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return new RefreshResult(
                RefreshOutcome.Replayed, record.SubjectId, record.SubjectName, record.Persistent);
        }

        if (record.ExpiresUtc <= now)
        {
            return new RefreshResult(
                RefreshOutcome.Expired, record.SubjectId, record.SubjectName, record.Persistent);
        }

        record.RevokedUtc = now;
        record.RevokedReason = "Rotated.";
        record.ReplacedByHash = replacementHash;

        db.RefreshTokens.Add(new RefreshTokenRecord
        {
            SubjectId = record.SubjectId,
            SubjectName = record.SubjectName,
            TokenHash = replacementHash,
            IssuedUtc = now,
            ExpiresUtc = replacementExpiresAt,
            IssuedForIp = issuedForIp,
            Persistent = record.Persistent,
        });

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new RefreshResult(RefreshOutcome.Ok, record.SubjectId, record.SubjectName, record.Persistent);
    }

    public async Task RevokeAsync(string tokenHash, string reason, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();

        await db.RefreshTokens
            .Where(t => t.TokenHash == tokenHash && t.RevokedUtc == null)
            .ExecuteUpdateAsync(
                t => t.SetProperty(x => x.RevokedUtc, now).SetProperty(x => x.RevokedReason, reason),
                cancellationToken);
    }

    public async Task RevokeAllAsync(string subjectId, string reason, CancellationToken cancellationToken) =>
        await RevokeEveryTokenAsync(subjectId, reason, time.GetUtcNow(), cancellationToken);

    public async Task<int> DeleteDeadAsync(DateTimeOffset olderThan, CancellationToken cancellationToken) =>
        await db.RefreshTokens
            .Where(t => t.ExpiresUtc < olderThan || (t.RevokedUtc != null && t.RevokedUtc < olderThan))
            .ExecuteDeleteAsync(cancellationToken);

    private async Task RevokeEveryTokenAsync(
        string subjectId,
        string reason,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        await db.RefreshTokens
            .Where(t => t.SubjectId == subjectId && t.RevokedUtc == null)
            .ExecuteUpdateAsync(
                t => t.SetProperty(x => x.RevokedUtc, now).SetProperty(x => x.RevokedReason, reason),
                cancellationToken);
}
