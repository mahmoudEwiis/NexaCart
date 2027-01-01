using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using NexaCart.API.Authorization;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Reviews;
using NexaCart.Application.Users;

namespace NexaCart.API.Controllers.Admin;

[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/admin/reviews")]
[HasPermission(Permissions.ReviewsManage)]
public sealed class AdminReviewsController(IReviewAdminService reviews) : AdminControllerBase
{
    /// <summary>Returns the reviews that match the filters, the newest first.</summary>
    [HttpGet]
    [ProducesResponseType<ApiResponse<PagedResult<AdminReviewResponse>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAll(
        [FromQuery] AdminReviewsQuery query, CancellationToken cancellationToken) =>
        Success(await reviews.GetAllAsync(query, cancellationToken), "The reviews");

    /// <summary>Shows a review in the store.</summary>
    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType<ApiResponse<AdminReviewResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Approve(
        Guid id, ApproveReviewRequest request, CancellationToken cancellationToken) =>
        Success(await reviews.ApproveAsync(id, request, cancellationToken), "The review is in the store");

    /// <summary>Keeps a review out of the store, or takes it out again.</summary>
    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType<ApiResponse<AdminReviewResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Reject(
        Guid id, RejectReviewRequest request, CancellationToken cancellationToken) =>
        Success(await reviews.RejectAsync(id, request, cancellationToken), "The review is not in the store");
}
