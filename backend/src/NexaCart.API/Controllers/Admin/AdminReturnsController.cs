using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using NexaCart.API.Authorization;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Returns;
using NexaCart.Application.Users;

namespace NexaCart.API.Controllers.Admin;

[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/admin/returns")]
[HasPermission(Permissions.ReturnsManage)]
public sealed class AdminReturnsController(IReturnAdminService returns) : AdminControllerBase
{
    /// <summary>Returns the returns that match the filters, the newest first.</summary>
    [HttpGet]
    [ProducesResponseType<ApiResponse<PagedResult<AdminReturnResponse>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAll(
        [FromQuery] AdminReturnsQuery query, CancellationToken cancellationToken) =>
        Success(await returns.GetAllAsync(query, cancellationToken), "The returns");

    /// <summary>Returns one return.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<ApiResponse<AdminReturnResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(int id, CancellationToken cancellationToken) =>
        Success(await returns.GetAsync(id, cancellationToken), "The return");

    /// <summary>Lets the customer send the items.</summary>
    [HttpPost("{id:int}/approve")]
    [ProducesResponseType<ApiResponse<AdminReturnResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Approve(
        int id, ApproveReturnRequest request, CancellationToken cancellationToken) =>
        Success(await returns.ApproveAsync(id, request, cancellationToken), "The return was approved");

    /// <summary>Doesn't take the items back. The customer reads why.</summary>
    [HttpPost("{id:int}/reject")]
    [ProducesResponseType<ApiResponse<AdminReturnResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Reject(
        int id, RejectReturnRequest request, CancellationToken cancellationToken) =>
        Success(await returns.RejectAsync(id, request, cancellationToken), "The return was rejected");

    /// <summary>
    /// Records that the items arrived, and puts back into the stock what can be sold again. The refund is a separate
    /// step.
    /// </summary>
    [HttpPost("{id:int}/receive")]
    [ProducesResponseType<ApiResponse<AdminReturnResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Receive(
        int id, ReceiveReturnRequest request, CancellationToken cancellationToken) =>
        Success(await returns.ReceiveAsync(id, request, cancellationToken), "The items were received");
}
