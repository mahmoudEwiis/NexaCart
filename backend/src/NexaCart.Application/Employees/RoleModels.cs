using FluentValidation;
using NexaCart.Application.Users;

namespace NexaCart.Application.Employees;

/// <param name="Name">Built-in roles keep theirs.</param>
/// <param name="Permissions">The ones that others need are added, such as reading orders to change them.</param>
/// <param name="Version">Of the role that the employee saw. Not needed for a new one.</param>
public sealed record RoleRequest(string Name, IReadOnlyList<string> Permissions, string? Version = null);

public sealed class RoleRequestValidator : AbstractValidator<RoleRequest>
{
    public const int NameMaxLength = 50;

    public RoleRequestValidator()
    {
        RuleFor(request => request.Name).Cascade(CascadeMode.Stop).NotEmpty().MaximumLength(NameMaxLength);
        RuleFor(request => request.Permissions)
            .Cascade(CascadeMode.Stop)
            .NotNull()
            .Must(permissions => permissions.All(Permissions.All.Contains))
            .WithErrorCode("unknown_permission")
            .WithMessage("One of the permissions doesn't exist.");
    }
}

/// <param name="Id">Of the role.</param>
/// <param name="Name">Unique. The web application translates the names of built-in roles.</param>
/// <param name="IsBuiltIn">Whether it came with the store, so it can't be renamed or deleted.</param>
/// <param name="CanChange">False for super admins, who can always do everything.</param>
/// <param name="Permissions">What it allows.</param>
/// <param name="EmployeeCount">Who has it, also when they can't sign in.</param>
/// <param name="Version">Goes back with every change.</param>
public sealed record RoleResponse(
    Guid Id,
    string Name,
    bool IsBuiltIn,
    bool CanChange,
    IReadOnlyList<string> Permissions,
    int EmployeeCount,
    string Version);
