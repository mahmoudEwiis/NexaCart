using System.Globalization;
using Microsoft.AspNetCore.Identity;
using NexaCart.Application.Auditing;
using NexaCart.Application.Auth;
using NexaCart.Infrastructure.Email;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Identity;

internal sealed class AccountService(
    ApplicationDbContext db,
    UserManager<ApplicationUser> users,
    SessionService sessions,
    IAuditLog audit,
    AccountEmails emails) : IAccountService
{
    public async Task VerifyEmailAsync(VerifyEmailRequest request, CancellationToken cancellationToken)
    {
        var user = await FindActiveAsync(request.UserId);
        var token = AccountEmails.DecodeToken(request.Token);

        if (user is null || token is null || !(await users.ConfirmEmailAsync(user, token)).Succeeded)
        {
            throw AuthErrors.InvalidLink();
        }
    }

    public async Task ResendVerificationAsync(int userId, CancellationToken cancellationToken)
    {
        var user = await FindActiveAsync(userId) ?? throw AuthErrors.SessionEnded();
        if (!user.EmailConfirmed)
        {
            emails.SendVerification(user, await users.GenerateEmailConfirmationTokenAsync(user));
        }
    }

    public async Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        if (await users.FindByEmailAsync(request.Email.Trim()) is { IsActive: true } user)
        {
            emails.SendPasswordReset(user, await users.GeneratePasswordResetTokenAsync(user));
        }
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        var linkToken = AccountEmails.DecodeToken(request.Token) ?? throw AuthErrors.InvalidLink();

        var user = await db.InTransactionAsync(async ct =>
        {
            var token = linkToken;
            var user = await FindActiveAsync(request.UserId) ?? throw AuthErrors.InvalidLink();

            // An invited employee has no password to reset yet, but the same page chooses the first one.
            if (user.PasswordHash is null && await users.VerifyUserTokenAsync(
                user, TokenOptions.DefaultProvider, AccountEmails.InvitationPurpose, token))
            {
                token = await users.GeneratePasswordResetTokenAsync(user);
            }

            // Saved together with the password. The link proves who owns the email.
            user.EmailConfirmed = true;
            user.LockoutEnd = null;
            user.AccessFailedCount = 0;
            if (!(await users.ResetPasswordAsync(user, token, request.NewPassword)).Succeeded)
            {
                throw AuthErrors.InvalidLink();
            }

            audit.Record(AuditActions.PasswordReset, "User", user.Id, userId: user.Id);
            await db.SaveChangesAsync(ct);
            await sessions.RevokeAllAsync(user.Id, exceptId: null, ct);
            return user;
        }, cancellationToken);

        emails.SendPasswordChanged(user);
    }

    public async Task ChangePasswordAsync(
        int userId, Guid currentSessionId, ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var (user, changed) = await db.InTransactionAsync(async ct =>
        {
            var user = await FindActiveAsync(userId) ?? throw AuthErrors.SessionEnded();
            if (await users.IsLockedOutAsync(user)
                || !(await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword)).Succeeded)
            {
                return (user, false);
            }

            await users.ResetAccessFailedCountAsync(user);
            audit.Record(AuditActions.PasswordChanged, "User", userId);
            await db.SaveChangesAsync(ct);
            await sessions.RevokeAllAsync(userId, exceptId: currentSessionId, ct);
            return (user, true);
        }, cancellationToken);

        if (!changed)
        {
            // Counts like a failed login, so a stolen session can't be used to guess the password.
            if (!await users.IsLockedOutAsync(user))
            {
                await users.AccessFailedAsync(user);
            }

            throw AuthErrors.WrongPassword();
        }

        emails.SendPasswordChanged(user);
    }

    private async Task<ApplicationUser?> FindActiveAsync(int userId) =>
        await users.FindByIdAsync(userId.ToString(CultureInfo.InvariantCulture)) is { IsActive: true } user
            ? user
            : null;
}
