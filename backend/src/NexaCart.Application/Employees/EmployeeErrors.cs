using NexaCart.Application.Common.Exceptions;
using NexaCart.Domain.Common;

namespace NexaCart.Application.Employees;

public static class EmployeeErrors
{
    public static NotFoundException NotFound() => new("employee_not_found", "The employee was not found");

    public static ForbiddenException Yourself() =>
        new("own_account", "Somebody else has to change your roles or deactivate your account");

    /// <summary>Otherwise managing employees or roles would be a way to get every permission.</summary>
    public static ForbiddenException NotAllowed() =>
        new("beyond_own_permissions", "You can't give, take or manage permissions that you don't have yourself");

    public static ConflictException RolesChanged() =>
        new("employee_roles_changed", "Somebody else changed the roles of this employee");

    public static BusinessRuleException AlreadyJoined() =>
        new("employee_already_joined", "This employee has already chosen a password");

    public static ConflictException Inactive() =>
        new("employee_inactive", "Activate the account of this employee first");
}

public static class RoleErrors
{
    public static NotFoundException NotFound() => new("role_not_found", "The role was not found");

    public static BusinessRuleException Unknown() => new("unknown_role", "One of the roles doesn't exist any more");

    public static ConflictException NameTaken(Exception? innerException = null) =>
        new("role_name_taken", "Another role has this name", innerException) { Fields = ["name"] };

    public static ConflictException Changed() => new("role_changed", "Somebody else changed this role");

    public static ConflictException InUse() => new("role_in_use", "Some employees still have this role");

    public static BusinessRuleException BuiltIn() =>
        new("role_built_in", "This role came with the store and has to stay as it is");
}
