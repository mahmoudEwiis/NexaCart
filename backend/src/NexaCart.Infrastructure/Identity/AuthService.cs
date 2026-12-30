using System.Globalization;
using Microsoft.AspNetCore.Identity;
using NexaCart.Application.Auth;
using NexaCart.Application.Users;
using NexaCart.Infrastructure.Email;

namespace NexaCart.Infrastructure.Identity;

internal sealed class AuthService(
    UserManager<ApplicationUser> users,
    UserCreator userCreator,
    SessionService sessions,
    AccessTokenIssuer accessTokens,
    AccountEmails emails) : IAuthService
{
    private static string? _unknownUserHash;

    public async Task<UserResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        var user = await userCreator.CreateAsync(
            request.FullName, request.Email, request.PhoneNumber, request.Password,
            request.Language ?? Languages.English, Roles.Customer, cancellationToken);
        emails.SendVerification(user, await users.GenerateEmailConfirmationTokenAsync(user));

        return ToResponse(user, [Roles.Customer]);
    }

    public async Task<AuthTokens> LoginAsync(
        LoginRequest request, string? userAgent, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null)
        {
            SimulatePasswordCheck(request.Password);
            throw AuthErrors.InvalidCredentials();
        }

        // Always checks the password, so a locked account doesn't answer faster than others.
        var passwordIsCorrect = await users.CheckPasswordAsync(user, request.Password);

        if (await users.IsLockedOutAsync(user))
        {
            throw AuthErrors.InvalidCredentials();
        }

        if (!passwordIsCorrect)
        {
            await users.AccessFailedAsync(user);
            throw AuthErrors.InvalidCredentials();
        }

        if (!user.IsActive)
        {
            throw AuthErrors.AccountDisabled();
        }

        await users.ResetAccessFailedCountAsync(user);

        return await CreateTokensAsync(user, await sessions.StartAsync(user.Id, userAgent, cancellationToken));
    }

    public async Task<AuthTokens> RefreshAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        var renewed = await sessions.RotateAsync(refreshToken, cancellationToken);
        var user = await FindAsync(renewed.UserId);

        if (user is not { IsActive: true })
        {
            await sessions.RevokeAsync(renewed.SessionId, cancellationToken);
            throw AuthErrors.SessionEnded();
        }

        return await CreateTokensAsync(user, renewed);
    }

    public Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken) =>
        sessions.EndAsync(refreshToken, cancellationToken);

    public async Task<UserResponse> GetUserAsync(int userId, CancellationToken cancellationToken)
    {
        // The access token outlives a deleted or disabled account by a few minutes.
        var user = await FindAsync(userId);
        return user is { IsActive: true }
            ? ToResponse(user, await users.GetRolesAsync(user))
            : throw AuthErrors.SessionEnded();
    }

    private Task<ApplicationUser?> FindAsync(int userId) =>
        users.FindByIdAsync(userId.ToString(CultureInfo.InvariantCulture));

    private async Task<AuthTokens> CreateTokensAsync(ApplicationUser user, IssuedRefreshToken refreshToken)
    {
        var roles = await users.GetRolesAsync(user);
        var (accessToken, expiresAt) = accessTokens.Issue(user.Id, refreshToken.SessionId, roles);

        return new AuthTokens(
            new LoginResponse(accessToken, expiresAt, ToResponse(user, roles)),
            refreshToken.Value,
            refreshToken.ExpiresAt);
    }

    private static UserResponse ToResponse(ApplicationUser user, IEnumerable<string> roles) =>
        new(user.Id, user.FullName, user.Email!, user.EmailConfirmed, user.PhoneNumber, [.. roles]);

    /// <summary>Takes as long as a real check, so response times don't reveal which emails have an account.</summary>
    private void SimulatePasswordCheck(string password)
    {
        var nobody = new ApplicationUser { FullName = "" };
        _unknownUserHash ??= users.PasswordHasher.HashPassword(nobody, Guid.NewGuid().ToString());
        users.PasswordHasher.VerifyHashedPassword(nobody, _unknownUserHash, password);
    }
}
