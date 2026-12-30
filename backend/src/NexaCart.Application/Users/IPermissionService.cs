namespace NexaCart.Application.Users;

public interface IPermissionService
{
    /// <summary>
    /// Reads what the user can do right now. Returns null when the session has ended or the account is disabled,
    /// even if the access token is still valid.
    /// </summary>
    Task<IReadOnlyList<string>?> FindForSessionAsync(int userId, Guid sessionId, CancellationToken cancellationToken);
}
