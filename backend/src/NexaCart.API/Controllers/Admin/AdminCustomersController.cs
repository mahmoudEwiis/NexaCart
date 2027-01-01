using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using NexaCart.API.Authorization;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Customers;
using NexaCart.Application.Users;

namespace NexaCart.API.Controllers.Admin;

[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/admin/customers")]
public sealed class AdminCustomersController(ICustomerAdminService customers) : AdminControllerBase
{
    /// <summary>Returns the customers that match the filters, in the order that was asked for.</summary>
    [HttpGet]
    [HasPermission(Permissions.CustomersRead)]
    [ProducesResponseType<ApiResponse<PagedResult<CustomerSummary>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAll(
        [FromQuery] CustomersQuery query, CancellationToken cancellationToken) =>
        Success(await customers.GetAllAsync(query, cancellationToken), "The customers");

    /// <summary>Returns how many of the customers that match the search can sign in, and how many can't.</summary>
    [HttpGet("counts")]
    [HasPermission(Permissions.CustomersRead)]
    [ProducesResponseType<ApiResponse<CustomerCounts>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetCounts(
        [FromQuery] CustomerCountsQuery query, CancellationToken cancellationToken) =>
        Success(await customers.CountAsync(query, cancellationToken), "The number of customers");

    /// <summary>Returns a customer with what came of the orders. The orders themselves are at /admin/orders.</summary>
    [HttpGet("{id:guid}")]
    [HasPermission(Permissions.CustomersRead)]
    [ProducesResponseType<ApiResponse<CustomerResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Success(await customers.GetAsync(id, cancellationToken), "The customer");

    /// <summary>
    /// Activates or deactivates an account. A deactivated customer is signed out everywhere and can't sign in, but the
    /// orders go on.
    /// </summary>
    [HttpPatch("{id:guid}/status")]
    [HasPermission(Permissions.CustomersManage)]
    [ProducesResponseType<ApiResponse<CustomerResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ChangeStatus(
        Guid id, AccountStatusRequest request, CancellationToken cancellationToken) =>
        Success(await customers.ChangeStatusAsync(id, request, cancellationToken), "The status was changed");
}
