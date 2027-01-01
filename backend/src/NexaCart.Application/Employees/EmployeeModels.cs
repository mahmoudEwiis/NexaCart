using FluentValidation;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Users;

namespace NexaCart.Application.Employees;

public static class EmployeeRules
{
    public const int SearchMaxLength = 100;
    public const int MaxRoles = 20;

    public static IRuleBuilderOptions<T, IReadOnlyList<Guid>> ValidRoleIds<T>(
        this IRuleBuilderInitial<T, IReadOnlyList<Guid>> rule) =>
        rule.Cascade(CascadeMode.Stop).NotEmpty().Must(ids => ids.Count <= MaxRoles);
}

/// <summary>Newest first.</summary>
public sealed record EmployeesQuery : PageRequest
{
    /// <summary>A part of the name, the email or the phone number.</summary>
    public string? Search { get; init; }

    public Guid? RoleId { get; init; }

    /// <summary>Whether the employee can sign in. Both when it is left out.</summary>
    public bool? IsActive { get; init; }
}

public sealed class EmployeesQueryValidator : PageRequestValidator<EmployeesQuery>
{
    public EmployeesQueryValidator() =>
        RuleFor(query => query.Search).MaximumLength(EmployeeRules.SearchMaxLength);
}

/// <summary>The employee chooses the password, with a link that is sent to the email.</summary>
/// <param name="FullName">What the employee is called.</param>
/// <param name="Email">Must not have an account yet.</param>
/// <param name="PhoneNumber">Written as 01xxxxxxxxx or +201xxxxxxxxx.</param>
/// <param name="Language">What the employee gets emails in.</param>
/// <param name="RoleIds">At least one.</param>
public sealed record EmployeeRequest(
    string FullName, string Email, string PhoneNumber, string Language, IReadOnlyList<Guid> RoleIds);

public sealed class EmployeeRequestValidator : AbstractValidator<EmployeeRequest>
{
    public EmployeeRequestValidator()
    {
        RuleFor(request => request.FullName).ValidFullName();
        RuleFor(request => request.Email).ValidEmail();
        RuleFor(request => request.PhoneNumber).ValidPhoneNumber();
        RuleFor(request => request.Language).SupportedLanguage();
        RuleFor(request => request.RoleIds).ValidRoleIds();
    }
}

/// <param name="RoleIds">All roles of the employee, at least one.</param>
public sealed record EmployeeRolesRequest(IReadOnlyList<Guid> RoleIds);

public sealed class EmployeeRolesRequestValidator : AbstractValidator<EmployeeRolesRequest>
{
    public EmployeeRolesRequestValidator() => RuleFor(request => request.RoleIds).ValidRoleIds();
}

public sealed record RoleReference(Guid Id, string Name);

/// <param name="Id">Of the account.</param>
/// <param name="FullName">What the employee is called.</param>
/// <param name="Email">What the employee signs in with.</param>
/// <param name="PhoneNumber">Written as +201xxxxxxxxx.</param>
/// <param name="IsActive">Whether the employee can sign in.</param>
/// <param name="IsInvited">Whether the employee still has to choose a password.</param>
/// <param name="Roles">Without the role of customers.</param>
/// <param name="CreatedAt">When the account was made.</param>
public sealed record EmployeeSummary(
    Guid Id,
    string FullName,
    string Email,
    string? PhoneNumber,
    bool IsActive,
    bool IsInvited,
    IReadOnlyList<RoleReference> Roles,
    DateTimeOffset CreatedAt);

/// <param name="Employee">What the list shows too.</param>
/// <param name="Permissions">What all roles together allow.</param>
/// <param name="LastSeenAt">When a device of the employee last asked for something. Null when there is none.</param>
/// <param name="CanManage">Whether the reader may change this employee.</param>
/// <param name="Deactivation">Why the employee can't sign in. Null for an active account.</param>
public sealed record EmployeeResponse(
    EmployeeSummary Employee,
    IReadOnlyList<string> Permissions,
    DateTimeOffset? LastSeenAt,
    bool CanManage,
    DeactivationResponse? Deactivation);
