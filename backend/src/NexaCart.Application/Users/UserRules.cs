using FluentValidation;

namespace NexaCart.Application.Users;

/// <summary>The rules of user fields, shared by every request that has them.</summary>
public static class UserRules
{
    public const int FullNameMaxLength = 100;
    public const int EmailMaxLength = 256;
    public const int PasswordMinLength = 8;

    /// <summary>Hashing a longer password would only cost the server time.</summary>
    public const int PasswordMaxLength = 128;

    public static IRuleBuilderOptions<T, string> ValidFullName<T>(this IRuleBuilderInitial<T, string> rule) =>
        rule.Cascade(CascadeMode.Stop).NotEmpty().MaximumLength(FullNameMaxLength);

    public static IRuleBuilderOptions<T, string> ValidEmail<T>(this IRuleBuilderInitial<T, string> rule) =>
        rule.Cascade(CascadeMode.Stop).NotEmpty().MaximumLength(EmailMaxLength).EmailAddress();

    public static IRuleBuilderOptions<T, string> ValidNewPassword<T>(this IRuleBuilderInitial<T, string> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .NotEmpty()
            .MinimumLength(PasswordMinLength)
            .MaximumLength(PasswordMaxLength)
            .Must(password => password.Any(char.IsLetter) && password.Any(char.IsAsciiDigit))
            .WithErrorCode("password_too_simple")
            .WithMessage("The password needs at least one letter and one number.");

    /// <summary>An Egyptian mobile number, written as 01xxxxxxxxx or +201xxxxxxxxx.</summary>
    public static IRuleBuilderOptions<T, string> ValidPhoneNumber<T>(this IRuleBuilderInitial<T, string> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .NotEmpty()
            .Matches(@"^(\+20|0)1[0125][0-9]{8}\z")
            .WithErrorCode("phone_number")
            .WithMessage("Enter an Egyptian mobile number, such as 01012345678.");

    public static IRuleBuilderOptions<T, string?> SupportedLanguage<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(language => language is not null && Languages.IsSupported(language))
            .WithErrorCode("unsupported_language")
            .WithMessage("The language must be \"en\" or \"ar\".");

    /// <summary>Stores both ways of writing a valid number as one: +201xxxxxxxxx.</summary>
    public static string NormalizePhoneNumber(string phoneNumber) =>
        phoneNumber.StartsWith('+') ? phoneNumber : $"+2{phoneNumber}";
}
