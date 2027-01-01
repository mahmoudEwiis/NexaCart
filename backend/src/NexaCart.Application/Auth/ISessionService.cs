namespace NexaCart.Application.Auth;

/// <summary>Lets users see and end their own sessions.</summary>
public interface ISessionService
{
    Task<IReadOnlyList<SessionResponse>> GetActiveAsync(
        Guid userId, Guid currentSessionId, CancellationToken cancellationToken);

    Task EndAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken);

    Task EndOthersAsync(Guid userId, Guid currentSessionId, CancellationToken cancellationToken);
}
