namespace NexaCart.Application.Auth;

public sealed record RegisterRequest(string FullName, string Email, string PhoneNumber, string Password);

public sealed record LoginRequest(string Email, string Password);

public sealed record UserResponse(
    int Id, string FullName, string Email, string? PhoneNumber, IReadOnlyList<string> Roles);

/// <summary>Send the access token as "Authorization: Bearer". The refresh token is only in a cookie.</summary>
public sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt, UserResponse User);

public sealed record AuthTokens(LoginResponse Response, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt);
