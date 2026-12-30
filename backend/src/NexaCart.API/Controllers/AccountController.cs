using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NexaCart.API.RateLimiting;
using NexaCart.Application.Auth;
using NexaCart.Application.Common.Interfaces;

namespace NexaCart.API.Controllers;

[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/auth")]
[EnableRateLimiting(RateLimitingExtensions.CredentialsPolicy)]
[ProducesResponseType(StatusCodes.Status204NoContent)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
public sealed class AccountController(IAccountService account, ICurrentUser currentUser) : ApiControllerBase
{
    /// <summary>Confirms the email with the values from the emailed link.</summary>
    [AllowAnonymous]
    [HttpPost("verify-email")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> VerifyEmail(VerifyEmailRequest request, CancellationToken cancellationToken)
    {
        await account.VerifyEmailAsync(request, cancellationToken);
        return NoContent();
    }

    /// <summary>Sends the verification link again, at most once a minute.</summary>
    [HttpPost("resend-verification")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ResendVerification(CancellationToken cancellationToken)
    {
        await account.ResendVerificationAsync(currentUser.Id, cancellationToken);
        return NoContent();
    }

    /// <summary>Emails a reset link. The answer is the same when the email has no account.</summary>
    [AllowAnonymous]
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(
        ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        await account.ForgotPasswordAsync(request, cancellationToken);
        return NoContent();
    }

    /// <summary>Sets a new password with the values from the emailed link, and ends every session.</summary>
    [AllowAnonymous]
    [HttpPost("reset-password")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        await account.ResetPasswordAsync(request, cancellationToken);
        return NoContent();
    }

    /// <summary>Changes the password, and ends the sessions of the other devices.</summary>
    [HttpPost("change-password")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ChangePassword(
        ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        await account.ChangePasswordAsync(currentUser.Id, currentUser.SessionId, request, cancellationToken);
        return NoContent();
    }
}
