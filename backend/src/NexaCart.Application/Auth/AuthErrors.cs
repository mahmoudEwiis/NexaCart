using NexaCart.Application.Common.Exceptions;
using NexaCart.Domain.Common;

namespace NexaCart.Application.Auth;

public static class AuthErrors
{
    public static ConflictException EmailTaken(Exception? innerException = null) =>
        new("email_taken", "An account with this email already exists", innerException);

    /// <summary>Also used for locked accounts, so the answer doesn't reveal which emails have one.</summary>
    public static UnauthorizedException InvalidCredentials() =>
        new("invalid_credentials", "The email or password is incorrect, or there were too many attempts");

    /// <summary>Only returned after the right password.</summary>
    public static ForbiddenException AccountDisabled() => new("account_disabled", "This account is disabled");

    public static UnauthorizedException SessionEnded() => new("session_ended", "Sign in again to continue");

    /// <summary>Another tab refreshed at the same moment. The browser has the new cookie by now.</summary>
    public static ConflictException RefreshInProgress() =>
        new("refresh_in_progress", "The session was just refreshed. Try again");

    /// <summary>One answer for every reason, so links can't be used to find out which accounts exist.</summary>
    public static BusinessRuleException InvalidLink() =>
        new("invalid_link", "The link is not valid, was already used or has expired");

    public static BusinessRuleException WrongPassword() =>
        new("wrong_password", "The current password is incorrect, or there were too many attempts");

    public static ConflictException ProfileChanged() =>
        new("profile_changed", "The profile was changed at the same moment. Try again");

    public static NotFoundException SessionNotFound() => new("session_not_found", "The session has already ended");
}
