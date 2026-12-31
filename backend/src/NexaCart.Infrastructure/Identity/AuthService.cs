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
    PermissionService permissions,
    AccountEmails emails) : IAuthService
{
    private static string? _unknownUserHash;

    public async Task<UserResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        var user = await userCreator.CreateAsync(
            new ApplicationUser
            {
                FullName = request.FullName,
                Email = request.Email,
                PhoneNumber = UserRules.NormalizePhoneNumber(request.PhoneNumber),
                Language = request.Language ?? Languages.English
            },
            request.Password,
            Roles.Customer,
            cancellationToken);
        emails.SendVerification(user, await users.GenerateEmailConfirmationTokenAsync(user));

        return await ToResponseAsync(user, [Roles.Customer], cancellationToken);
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

        return await CreateTokensAsync(
            user, await sessions.StartAsync(user.Id, userAgent, cancellationToken), cancellationToken);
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

        return await CreateTokensAsync(user, renewed, cancellationToken);
    }

    public Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken) =>
        sessions.EndAsync(refreshToken, cancellationToken);

    public async Task<UserResponse> GetUserAsync(int userId, CancellationToken cancellationToken)
    {
        var user = await GetActiveAsync(userId);
        return await ToResponseAsync(user, await users.GetRolesAsync(user), cancellationToken);
    }

    public async Task<UserResponse> UpdateProfileAsync(
        int userId, UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        var user = await GetActiveAsync(userId);
        user.FullName = request.FullName.Trim();
        user.PhoneNumber = UserRules.NormalizePhoneNumber(request.PhoneNumber);
        user.Language = request.Language;

        // Fails only when another request changed the user after it was loaded.
        if (!(await users.UpdateAsync(user)).Succeeded)
        {
            throw AuthErrors.ProfileChanged();
        }

        return await ToResponseAsync(user, await users.GetRolesAsync(user), cancellationToken);
    }

    /// <summary>The access token outlives a deleted or disabled account by a few minutes.</summary>
    private async Task<ApplicationUser> GetActiveAsync(int userId) =>
        await FindAsync(userId) is { IsActive: true } user ? user : throw AuthErrors.SessionEnded();

    private Task<ApplicationUser?> FindAsync(int userId) =>
        users.FindByIdAsync(userId.ToString(CultureInfo.InvariantCulture));

    private async Task<AuthTokens> CreateTokensAsync(
        ApplicationUser user, IssuedRefreshToken refreshToken, CancellationToken cancellationToken)
    {
        var roles = await users.GetRolesAsync(user);
        var (accessToken, expiresAt) = accessTokens.Issue(user.Id, refreshToken.SessionId, roles);

        return new AuthTokens(
            new LoginResponse(accessToken, expiresAt, await ToResponseAsync(user, roles, cancellationToken)),
            refreshToken.Value,
            refreshToken.ExpiresAt);
    }

    private async Task<UserResponse> ToResponseAsync(
        ApplicationUser user, IEnumerable<string> roles, CancellationToken cancellationToken) => new(
        user.Id,
        user.FullName,
        user.Email!,
        user.EmailConfirmed,
        user.PhoneNumber,
        user.Language,
        [.. roles],
        await permissions.GetForUserAsync(user.Id, cancellationToken));

    /// <summary>Takes as long as a real check, so response times don't reveal which emails have an account.</summary>
    private void SimulatePasswordCheck(string password)
    {
        var nobody = new ApplicationUser { FullName = "" };
        _unknownUserHash ??= users.PasswordHasher.HashPassword(nobody, Guid.NewGuid().ToString());
        users.PasswordHasher.VerifyHashedPassword(nobody, _unknownUserHash, password);
    }
}
