using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using NexaCart.API.Authorization;
using NexaCart.Application.Common.Interfaces;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Employees;
using NexaCart.Application.Users;

namespace NexaCart.API.Controllers.Admin;

[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/admin/roles")]
public sealed class AdminRolesController(IRoleService roles, ICurrentUser currentUser) : AdminControllerBase
{
    /// <summary>Returns the roles of employees with what each one allows.</summary>
    [HttpGet]
    [HasPermission(Permissions.RolesManage, Permissions.UsersRead)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<RoleResponse>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) =>
        Success(await roles.GetAllAsync(cancellationToken), "The roles");

    [HttpGet("{id:guid}")]
    [HasPermission(Permissions.RolesManage, Permissions.UsersRead)]
    [ProducesResponseType<ApiResponse<RoleResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Success(await roles.GetAsync(id, cancellationToken), "The role");

    [HttpPost]
    [HasPermission(Permissions.RolesManage)]
    [ProducesResponseType<ApiResponse<RoleResponse>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(RoleRequest request, CancellationToken cancellationToken)
    {
        var role = await roles.CreateAsync(request, currentUser.Id, cancellationToken);
        return CreatedResponse(nameof(Get), new { id = role.Id }, role, "The role was added");
    }

    /// <summary>Changes what a role allows, at once for everybody who has it.</summary>
    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.RolesManage)]
    [ProducesResponseType<ApiResponse<RoleResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Update(Guid id, RoleRequest request, CancellationToken cancellationToken) =>
        Success(await roles.UpdateAsync(id, request, currentUser.Id, cancellationToken), "The role was changed");

    /// <summary>Deletes a role that nobody has.</summary>
    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.RolesManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await roles.DeleteAsync(id, currentUser.Id, cancellationToken);
        return NoContent();
    }
}
