using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NexaCart.Application.Auth;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Identity;

internal sealed record IssuedRefreshToken(Guid UserId, Guid SessionId, string Value, DateTimeOffset ExpiresAt);

/// <summary>Starts, renews and ends the sessions of signed-in devices.</summary>
internal sealed class SessionService(ApplicationDbContext db, IOptions<JwtOptions> options, TimeProvider clock)
    : ISessionService
{
    /// <summary>Two tabs can refresh at once. The slower one isn't a thief.</summary>
    private static readonly TimeSpan RotationGracePeriod = TimeSpan.FromSeconds(10);

    private TimeSpan Lifetime => TimeSpan.FromDays(options.Value.RefreshTokenDays);

    public async Task<IssuedRefreshToken> StartAsync(
        Guid userId, string? userAgent, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        await db.UserSessions
            .Where(session => session.UserId == userId && session.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken);

        var token = RefreshToken.Create(Guid.CreateVersion7(now));
        var session = new UserSession
        {
            Id = token.SessionId,
            UserId = userId,
            TokenHash = token.Hash,
            UserAgent = userAgent?.Length > UserSession.UserAgentMaxLength
                ? userAgent[..UserSession.UserAgentMaxLength]
                : userAgent,
            CreatedAt = now,
            LastUsedAt = now,
            ExpiresAt = now + Lifetime
        };
        db.UserSessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);

        return new IssuedRefreshToken(userId, session.Id, token.Value, session.ExpiresAt);
    }

    /// <summary>Exchanges the token for a new one. Every token works once.</summary>
    public async Task<IssuedRefreshToken> RotateAsync(string? value, CancellationToken cancellationToken)
    {
        if (!RefreshToken.TryParse(value, out var current))
        {
            throw AuthErrors.SessionEnded();
        }

        var now = clock.GetUtcNow();
        var expiresAt = now + Lifetime;
        var next = RefreshToken.Create(current.SessionId);

        // One statement, so of several requests with the same token only one matches the row.
        var rotated = await db.UserSessions
            .Where(session => session.Id == current.SessionId
                && session.TokenHash == current.Hash
                && session.RevokedAt == null
                && session.ExpiresAt > now)
            .ExecuteUpdateAsync(set => set
                .SetProperty(session => session.PreviousTokenHash, session => session.TokenHash)
                .SetProperty(session => session.TokenHash, next.Hash)
                .SetProperty(session => session.LastUsedAt, now)
                .SetProperty(session => session.ExpiresAt, expiresAt), cancellationToken);

        var stored = await db.UserSessions.AsNoTracking()
            .SingleOrDefaultAsync(session => session.Id == current.SessionId, cancellationToken);

        if (stored is null)
        {
            throw AuthErrors.SessionEnded();
        }

        if (rotated == 1)
        {
            return new IssuedRefreshToken(stored.UserId, stored.Id, next.Value, expiresAt);
        }

        if (stored.RevokedAt is null
            && stored.PreviousTokenHash == current.Hash
            && now - stored.LastUsedAt <= RotationGracePeriod)
        {
            throw AuthErrors.RefreshInProgress();
        }

        // An old token came back, so someone else may have a copy. Neither copy may continue.
        await RevokeAsync(current.SessionId, cancellationToken);
        throw AuthErrors.SessionEnded();
    }

    public Task EndAsync(string? value, CancellationToken cancellationToken) =>
        RefreshToken.TryParse(value, out var token)
            ? RevokeAsync(
                db.UserSessions.Where(session => session.Id == token.SessionId
                    && (session.TokenHash == token.Hash || session.PreviousTokenHash == token.Hash)),
                cancellationToken)
            : Task.CompletedTask;

    public async Task<IReadOnlyList<SessionResponse>> GetActiveAsync(
        Guid userId, Guid currentSessionId, CancellationToken cancellationToken) =>
        await Active(userId)
            .OrderByDescending(session => session.LastUsedAt)
            .Select(session => new SessionResponse(
                session.Id, session.UserAgent, session.CreatedAt, session.LastUsedAt, session.Id == currentSessionId))
            .ToListAsync(cancellationToken);

    public async Task EndAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken)
    {
        var ended = await RevokeAsync(Active(userId).Where(session => session.Id == sessionId), cancellationToken);
        if (ended == 0)
        {
            throw AuthErrors.SessionNotFound();
        }
    }

    public Task EndOthersAsync(Guid userId, Guid currentSessionId, CancellationToken cancellationToken) =>
        RevokeAllAsync(userId, currentSessionId, cancellationToken);

    public Task RevokeAllAsync(Guid userId, Guid? exceptId, CancellationToken cancellationToken) =>
        RevokeAsync(Active(userId).Where(session => session.Id != exceptId), cancellationToken);

    public Task RevokeAsync(Guid sessionId, CancellationToken cancellationToken) =>
        RevokeAsync(db.UserSessions.Where(session => session.Id == sessionId), cancellationToken);

    private IQueryable<UserSession> Active(Guid userId)
    {
        var now = clock.GetUtcNow();
        return db.UserSessions.Where(session =>
            session.UserId == userId && session.RevokedAt == null && session.ExpiresAt > now);
    }

    private Task<int> RevokeAsync(IQueryable<UserSession> sessions, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        return sessions
            .Where(session => session.RevokedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(session => session.RevokedAt, now), cancellationToken);
    }
}
