using FluentValidation;
using NexaCart.Application.Users;

namespace NexaCart.Application.Auth;

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(request => request.FullName).ValidFullName();
        RuleFor(request => request.Email).ValidEmail();
        RuleFor(request => request.PhoneNumber).ValidPhoneNumber();
        RuleFor(request => request.Password).ValidNewPassword();
    }
}

/// <summary>Only checks that there is something to compare, so old accounts keep working when the rules change.</summary>
public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(request => request.Email).NotEmpty().MaximumLength(UserRules.EmailMaxLength);
        RuleFor(request => request.Password).NotEmpty().MaximumLength(UserRules.PasswordMaxLength);
    }
}
