using System.Text.Json.Serialization;
using FluentValidation;

namespace NexaCart.Application.Users;

/// <param name="IsActive">Whether the user can sign in.</param>
/// <param name="Reason">Needed to deactivate an account. Only employees read it.</param>
public sealed record AccountStatusRequest([property: JsonRequired] bool IsActive, string? Reason = null);

public sealed class AccountStatusRequestValidator : AbstractValidator<AccountStatusRequest>
{
    public const int ReasonMaxLength = 500;

    public AccountStatusRequestValidator() => RuleFor(request => request.Reason)
        .NotEmpty().When(request => !request.IsActive, ApplyConditionTo.CurrentValidator)
        .MaximumLength(ReasonMaxLength);
}

/// <param name="Reason">What the employee wrote.</param>
/// <param name="UserName">Who did it.</param>
/// <param name="CreatedAt">When it happened.</param>
public sealed record DeactivationResponse(string? Reason, string? UserName, DateTimeOffset CreatedAt);
