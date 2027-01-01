namespace NexaCart.Application.Auth;

/// <summary>Proves who owns an account's email, and replaces its password.</summary>
public interface IAccountService
{
    Task VerifyEmailAsync(VerifyEmailRequest request, CancellationToken cancellationToken);

    Task ResendVerificationAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Does nothing when the email has no account, without telling the caller.</summary>
    Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken);

    /// <summary>Also signs the user out everywhere.</summary>
    Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken);

    /// <summary>Also signs the user out on every other device.</summary>
    Task ChangePasswordAsync(
        Guid userId, Guid currentSessionId, ChangePasswordRequest request, CancellationToken cancellationToken);
}
