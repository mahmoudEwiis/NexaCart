namespace NexaCart.Application.Auth;

public interface IAuthService
{
    Task<UserResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken);

    Task<AuthTokens> LoginAsync(LoginRequest request, string? userAgent, CancellationToken cancellationToken);

    Task<AuthTokens> RefreshAsync(string? refreshToken, CancellationToken cancellationToken);

    Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken);

    Task<UserResponse> GetUserAsync(Guid userId, CancellationToken cancellationToken);

    Task<UserResponse> UpdateProfileAsync(
        Guid userId, UpdateProfileRequest request, CancellationToken cancellationToken);
}
