using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NexaCart.API.Common;
using NexaCart.API.RateLimiting;
using NexaCart.Application.Auth;
using NexaCart.Application.Carts;
using NexaCart.Application.Common.Interfaces;
using NexaCart.Application.Common.Models;

namespace NexaCart.API.Controllers;

/// <summary>The cart of the signed-in customer, or of the guest that the cookie belongs to.</summary>
[ApiVersion(1.0)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class CartController(ICartService carts, ICurrentUser currentUser) : ApiControllerBase
{
    /// <summary>Returns the cart with the prices and stock of this moment. It is empty before the first item.</summary>
    [AllowAnonymous]
    [HttpGet]
    [ProducesResponseType<ApiResponse<CartResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) =>
        Success(await carts.GetAsync(GetOwner(), cancellationToken), "The cart");

    /// <summary>Adds a variant, or more of it when it is already there. Gives a new guest a cookie.</summary>
    [AllowAnonymous]
    [HttpPost("items")]
    [ProducesResponseType<ApiResponse<CartResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> AddItem(AddCartItemRequest request, CancellationToken cancellationToken) =>
        Saved(await carts.AddItemAsync(GetOwner(), request, cancellationToken), "The item was added");

    /// <summary>Changes the quantity of an item.</summary>
    [AllowAnonymous]
    [HttpPut("items/{id:guid}")]
    [ProducesResponseType<ApiResponse<CartResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UpdateItem(
        Guid id, UpdateCartItemRequest request, CancellationToken cancellationToken) =>
        Saved(await carts.UpdateItemAsync(GetOwner(), id, request, cancellationToken), "The quantity was changed");

    /// <summary>Removes an item, and returns what is left.</summary>
    [AllowAnonymous]
    [HttpDelete("items/{id:guid}")]
    [ProducesResponseType<ApiResponse<CartResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveItem(Guid id, CancellationToken cancellationToken) =>
        Saved(await carts.RemoveItemAsync(GetOwner(), id, cancellationToken), "The item was removed");

    /// <summary>
    /// Applies a coupon to the cart, instead of the one it had. It is checked again when the order is placed.
    /// </summary>
    [AllowAnonymous]
    [HttpPut("coupon")]
    [EnableRateLimiting(RateLimitingExtensions.CouponsPolicy)]
    [ProducesResponseType<ApiResponse<CartResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ApplyCoupon(ApplyCouponRequest request, CancellationToken cancellationToken) =>
        Saved(await carts.ApplyCouponAsync(GetOwner(), request, cancellationToken), "The coupon was applied");

    /// <summary>Removes the coupon, if there is one.</summary>
    [AllowAnonymous]
    [HttpDelete("coupon")]
    [ProducesResponseType<ApiResponse<CartResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> RemoveCoupon(CancellationToken cancellationToken) =>
        Saved(await carts.RemoveCouponAsync(GetOwner(), cancellationToken), "The coupon was removed");

    /// <summary>Empties the cart.</summary>
    [AllowAnonymous]
    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Clear(CancellationToken cancellationToken)
    {
        var owner = GetOwner();
        await carts.ClearAsync(owner, cancellationToken);
        if (owner.GuestToken is not null)
        {
            GuestCartCookie.Delete(Response);
        }

        return NoContent();
    }

    /// <summary>
    /// Moves the guest's cart to the signed-in customer's, and says which items didn't fit in full. Call it after
    /// signing in. It does nothing when there is no guest cart.
    /// </summary>
    [HttpPost("merge")]
    [ProducesResponseType<ApiResponse<CartMergeResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Merge(CancellationToken cancellationToken)
    {
        var guestToken = GuestCartCookie.Read(Request);
        var merged = await carts.MergeAsync(currentUser.Id, guestToken, cancellationToken);
        if (guestToken is not null)
        {
            GuestCartCookie.Delete(Response);
        }

        return Success(merged, "The carts were merged");
    }

    private CartOwner GetOwner()
    {
        if (currentUser.OptionalId is { } userId)
        {
            return new CartOwner(userId, GuestToken: null);
        }

        // An expired access token must be refreshed. Without this, the customer would suddenly see a guest's cart.
        return Request.Headers.Authorization.Count > 0
            ? throw AuthErrors.SessionEnded()
            : new CartOwner(UserId: null, GuestCartCookie.Read(Request));
    }

    private OkObjectResult Saved(SavedCart saved, string message)
    {
        if (saved.Token is not null)
        {
            GuestCartCookie.Write(Response, saved.Token);
        }

        return Success(saved.Cart, message);
    }
}
