using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using NexaCart.API.Authorization;
using NexaCart.Application.Common.Interfaces;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Employees;
using NexaCart.Application.Users;

namespace NexaCart.API.Controllers.Admin;

/// <summary>The people who work in the store. Customers are at /admin/customers.</summary>
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/admin/users")]
public sealed class AdminUsersController(IEmployeeService employees, ICurrentUser currentUser) : AdminControllerBase
{
    /// <summary>Returns the employees that match the filters, the newest first.</summary>
    [HttpGet]
    [HasPermission(Permissions.UsersRead)]
    [ProducesResponseType<ApiResponse<PagedResult<EmployeeSummary>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAll(
        [FromQuery] EmployeesQuery query, CancellationToken cancellationToken) =>
        Success(await employees.GetAllAsync(query, currentUser.Id, cancellationToken), "The employees");

    /// <summary>Returns how many of the employees that match the filters have each status.</summary>
    [HttpGet("counts")]
    [HasPermission(Permissions.UsersRead)]
    [ProducesResponseType<ApiResponse<EmployeeCounts>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetCounts(
        [FromQuery] EmployeeCountsQuery query, CancellationToken cancellationToken) =>
        Success(await employees.CountAsync(query, cancellationToken), "The number of employees");

    /// <summary>Returns an employee with everything that the roles allow.</summary>
    [HttpGet("{id:guid}")]
    [HasPermission(Permissions.UsersRead)]
    [ProducesResponseType<ApiResponse<EmployeeResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Success(await employees.GetAsync(id, currentUser.Id, cancellationToken), "The employee");

    /// <summary>Adds an employee, who gets an email with a link to choose a password.</summary>
    [HttpPost]
    [HasPermission(Permissions.UsersManage)]
    [ProducesResponseType<ApiResponse<EmployeeResponse>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Invite(EmployeeRequest request, CancellationToken cancellationToken)
    {
        var added = await employees.InviteAsync(request, currentUser.Id, cancellationToken);
        return CreatedResponse(nameof(Get), new { id = added.Employee.Id }, added, "The employee was invited");
    }

    /// <summary>Sends the link again to an employee who hasn't chosen a password yet.</summary>
    [HttpPost("{id:guid}/invitation")]
    [HasPermission(Permissions.UsersManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ResendInvitation(Guid id, CancellationToken cancellationToken)
    {
        await employees.ResendInvitationAsync(id, currentUser.Id, cancellationToken);
        return NoContent();
    }

    /// <summary>Replaces the roles of an employee. It works at once.</summary>
    [HttpPut("{id:guid}/roles")]
    [HasPermission(Permissions.UsersManage)]
    [ProducesResponseType<ApiResponse<EmployeeResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> SetRoles(
        Guid id, EmployeeRolesRequest request, CancellationToken cancellationToken) => Success(
        await employees.SetRolesAsync(id, request, currentUser.Id, cancellationToken), "The roles were changed");

    /// <summary>Activates or deactivates an account. A deactivated employee is signed out everywhere.</summary>
    [HttpPatch("{id:guid}/status")]
    [HasPermission(Permissions.UsersManage)]
    [ProducesResponseType<ApiResponse<EmployeeResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ChangeStatus(
        Guid id, AccountStatusRequest request, CancellationToken cancellationToken) => Success(
        await employees.ChangeStatusAsync(id, request, currentUser.Id, cancellationToken), "The status was changed");
}
