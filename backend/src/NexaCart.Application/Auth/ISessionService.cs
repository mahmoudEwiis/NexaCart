namespace NexaCart.Application.Auth;

/// <summary>Lets users see and end their own sessions.</summary>
public interface ISessionService
{
    Task<IReadOnlyList<SessionResponse>> GetActiveAsync(
        int userId, Guid currentSessionId, CancellationToken cancellationToken);

    Task EndAsync(int userId, Guid sessionId, CancellationToken cancellationToken);

    Task EndOthersAsync(int userId, Guid currentSessionId, CancellationToken cancellationToken);
}
