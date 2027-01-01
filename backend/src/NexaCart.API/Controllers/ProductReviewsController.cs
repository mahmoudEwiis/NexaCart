using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexaCart.Application.Common.Interfaces;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Reviews;

namespace NexaCart.API.Controllers;

[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/products/{productId:guid}/reviews")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
public sealed class ProductReviewsController(IReviewService reviews, ICurrentUser currentUser) : ApiControllerBase
{
    /// <summary>Lists the approved reviews of a product, the newest first.</summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<ApiResponse<PagedResult<ReviewResponse>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAll(
        Guid productId, [FromQuery] ProductReviewsQuery query, CancellationToken cancellationToken) =>
        Success(await reviews.GetAllAsync(productId, query, cancellationToken), "The reviews");

    /// <summary>Returns the signed-in customer's review, and whether they can write one.</summary>
    [HttpGet("mine")]
    [ProducesResponseType<ApiResponse<MyReviewResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetMine(Guid productId, CancellationToken cancellationToken) =>
        Success(await reviews.GetMineAsync(currentUser.Id, productId, cancellationToken), "The customer's review");

    /// <summary>Reviews a product that the customer received. An employee has to approve it.</summary>
    [HttpPost]
    [ProducesResponseType<ApiResponse<MyReviewResponse>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(
        Guid productId, SaveReviewRequest request, CancellationToken cancellationToken) =>
        CreatedResponse(
            nameof(GetMine),
            new { productId },
            await reviews.CreateAsync(currentUser.Id, productId, request, cancellationToken),
            "The review waits for approval");

    /// <summary>Changes the customer's review. An employee has to approve it again.</summary>
    [HttpPut("mine")]
    [ProducesResponseType<ApiResponse<MyReviewResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        Guid productId, SaveReviewRequest request, CancellationToken cancellationToken) =>
        Success(
            await reviews.UpdateAsync(currentUser.Id, productId, request, cancellationToken), "The review was saved");

    /// <summary>Deletes the customer's review, if there is one.</summary>
    [HttpDelete("mine")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Delete(Guid productId, CancellationToken cancellationToken)
    {
        await reviews.DeleteAsync(currentUser.Id, productId, cancellationToken);
        return NoContent();
    }
}
