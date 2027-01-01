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

    /// <summary>Returns how many of the reviews that match the filters have each status.</summary>
    [HttpGet("counts")]
    [ProducesResponseType<ApiResponse<AdminReviewCounts>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetCounts(
        [FromQuery] AdminReviewCountsQuery query, CancellationToken cancellationToken) =>
        Success(await reviews.CountAsync(query, cancellationToken), "The number of reviews");

    /// <summary>Shows many reviews in the store. Those that changed since the employee read them stay as they are.</summary>
    [HttpPost("approve")]
    [ProducesResponseType<ApiResponse<ReviewsDecidedResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ApproveAll(
        ApproveReviewsRequest request, CancellationToken cancellationToken) =>
        Success(await reviews.ApproveAllAsync(request, cancellationToken), "The reviews are in the store");

    /// <summary>
    /// Keeps many reviews out of the store, with one answer for all. Those that changed since the employee read them stay
    /// as they are.
    /// </summary>
    [HttpPost("reject")]
    [ProducesResponseType<ApiResponse<ReviewsDecidedResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RejectAll(
        RejectReviewsRequest request, CancellationToken cancellationToken) =>
        Success(await reviews.RejectAllAsync(request, cancellationToken), "The reviews are not in the store");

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
