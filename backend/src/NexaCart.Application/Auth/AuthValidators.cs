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
        RuleFor(request => request.Language)
            .SupportedLanguage()
            .When(request => request.Language is not null);
    }
}

public sealed class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator()
    {
        RuleFor(request => request.FullName).ValidFullName();
        RuleFor(request => request.PhoneNumber).ValidPhoneNumber();
        RuleFor(request => request.Language).SupportedLanguage();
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

public sealed class VerifyEmailRequestValidator : AbstractValidator<VerifyEmailRequest>
{
    public VerifyEmailRequestValidator() => RuleFor(request => request.Token).NotEmpty().MaximumLength(2000);
}

public sealed class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator() => RuleFor(request => request.Email).ValidEmail();
}

public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(request => request.Token).NotEmpty().MaximumLength(2000);
        RuleFor(request => request.NewPassword).ValidNewPassword();
    }
}

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(request => request.CurrentPassword).NotEmpty().MaximumLength(UserRules.PasswordMaxLength);
        RuleFor(request => request.NewPassword)
            .ValidNewPassword()
            .NotEqual(request => request.CurrentPassword)
            .WithErrorCode("password_unchanged")
            .WithMessage("The new password must be different from the current one.");
    }
}
