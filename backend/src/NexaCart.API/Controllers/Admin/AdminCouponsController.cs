using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using NexaCart.API.Authorization;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Coupons;
using NexaCart.Application.Users;
using NexaCart.Domain.Coupons;

namespace NexaCart.API.Controllers.Admin;

[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/admin/coupons")]
[HasPermission(Permissions.CouponsManage)]
public sealed class AdminCouponsController(ICouponService coupons) : AdminControllerBase
{
    /// <summary>Returns the coupons that match the filters, the newest first.</summary>
    [HttpGet]
    [ProducesResponseType<ApiResponse<PagedResult<CouponSummary>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAll([FromQuery] CouponsQuery query, CancellationToken cancellationToken) =>
        Success(await coupons.GetAllAsync(query, cancellationToken), "The coupons");

    /// <summary>Returns how many coupons match in each state.</summary>
    [HttpGet("counts")]
    [ProducesResponseType<ApiResponse<IReadOnlyDictionary<CouponState, int>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetCounts(
        [FromQuery] CouponCountsQuery query, CancellationToken cancellationToken) =>
        Success(await coupons.CountAsync(query, cancellationToken), "The number of coupons");

    /// <summary>Returns a coupon with the products and categories it is limited to.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<ApiResponse<CouponResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Success(await coupons.GetAsync(id, cancellationToken), "The coupon");

    /// <summary>Returns the orders that have a coupon, the latest first. Cancelled orders don't count.</summary>
    [HttpGet("{id:guid}/usages")]
    [ProducesResponseType<ApiResponse<PagedResult<CouponUsageResponse>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUsages(
        Guid id, [FromQuery] CouponUsagesQuery query, CancellationToken cancellationToken) =>
        Success(await coupons.GetUsagesAsync(id, query, cancellationToken), "The usages");

    /// <summary>Adds a coupon.</summary>
    [HttpPost]
    [ProducesResponseType<ApiResponse<CouponResponse>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(CouponRequest request, CancellationToken cancellationToken)
    {
        var coupon = await coupons.CreateAsync(request, cancellationToken);
        return CreatedResponse(nameof(Get), new { id = coupon.Id }, coupon, "The coupon was added");
    }

    /// <summary>Replaces every field of a coupon. Orders that already have it stay as they are.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<ApiResponse<CouponResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Update(Guid id, CouponRequest request, CancellationToken cancellationToken) =>
        Success(await coupons.UpdateAsync(id, request, cancellationToken), "The coupon was saved");

    /// <summary>Turns a coupon on or off. Its dates and limits still count.</summary>
    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType<ApiResponse<CouponResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetStatus(
        Guid id, CouponStatusRequest request, CancellationToken cancellationToken) =>
        Success(await coupons.SetStatusAsync(id, request, cancellationToken), "The coupon was saved");

    /// <summary>Deletes a coupon that no order has. Turn others off instead.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await coupons.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
