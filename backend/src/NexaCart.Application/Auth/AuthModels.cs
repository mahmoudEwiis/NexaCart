namespace NexaCart.Application.Auth;

/// <summary>The language is "en" or "ar", for the emails sent to the user. English when it is left out.</summary>
public sealed record RegisterRequest(
    string FullName, string Email, string PhoneNumber, string Password, string? Language = null);

public sealed record LoginRequest(string Email, string Password);

/// <summary>Use the permissions to decide what to show. The API checks them again on every request.</summary>
public sealed record UserResponse(
    Guid Id,
    string FullName,
    string Email,
    bool EmailConfirmed,
    string? PhoneNumber,
    string Language,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions);

/// <summary>The email can't be changed here. The language is "en" or "ar", for the emails sent to the user.</summary>
public sealed record UpdateProfileRequest(string FullName, string PhoneNumber, string Language);

/// <summary>Send the access token as "Authorization: Bearer". The refresh token is only in a cookie.</summary>
public sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt, UserResponse User);

public sealed record AuthTokens(LoginResponse Response, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt);

/// <summary>The user id and token come from the emailed link.</summary>
public sealed record VerifyEmailRequest(Guid UserId, string Token);

public sealed record ForgotPasswordRequest(string Email);

/// <summary>The user id and token come from the emailed link.</summary>
public sealed record ResetPasswordRequest(Guid UserId, string Token, string NewPassword);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record SessionResponse(
    Guid Id, string? UserAgent, DateTimeOffset CreatedAt, DateTimeOffset LastUsedAt, bool IsCurrent);
