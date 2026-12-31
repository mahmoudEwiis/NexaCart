using NexaCart.Application.Common.Models;
using NexaCart.Application.Users;

namespace NexaCart.Application.Employees;

/// <summary>
/// Manages who works in the store. Nobody can change their own account here, or that of somebody who may do more.
/// </summary>
public interface IEmployeeService
{
    Task<PagedResult<EmployeeSummary>> GetAllAsync(EmployeesQuery query, CancellationToken cancellationToken);

    /// <param name="id">The employee.</param>
    /// <param name="readerId">Who is asking.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<EmployeeResponse> GetAsync(int id, int readerId, CancellationToken cancellationToken);

    /// <summary>Makes an account and sends a link to choose its password.</summary>
    Task<EmployeeResponse> InviteAsync(EmployeeRequest request, int managerId, CancellationToken cancellationToken);

    /// <summary>Sends the link again.</summary>
    Task ResendInvitationAsync(int id, int managerId, CancellationToken cancellationToken);

    /// <summary>Replaces the roles. It works at once, also on devices where the employee is signed in.</summary>
    Task<EmployeeResponse> SetRolesAsync(
        int id, EmployeeRolesRequest request, int managerId, CancellationToken cancellationToken);

    Task<EmployeeResponse> ChangeStatusAsync(
        int id, AccountStatusRequest request, int managerId, CancellationToken cancellationToken);
}

/// <summary>Manages what each role allows. Nobody can give or take a permission that they don't have.</summary>
public interface IRoleService
{
    /// <summary>Returns the roles of employees, the built-in ones first.</summary>
    Task<IReadOnlyList<RoleResponse>> GetAllAsync(CancellationToken cancellationToken);

    Task<RoleResponse> GetAsync(int id, CancellationToken cancellationToken);

    Task<RoleResponse> CreateAsync(RoleRequest request, int managerId, CancellationToken cancellationToken);

    Task<RoleResponse> UpdateAsync(int id, RoleRequest request, int managerId, CancellationToken cancellationToken);

    /// <summary>Only for roles that nobody has.</summary>
    Task DeleteAsync(int id, int managerId, CancellationToken cancellationToken);
}
