using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using NexaCart.Application.Carts;
using NexaCart.Application.Common.Interfaces;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Orders;

namespace NexaCart.API.Controllers;

/// <summary>The signed-in customer's orders. Guests have to sign in before they can order.</summary>
[ApiVersion(1.0)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class OrdersController(IOrderService orders, ICurrentUser currentUser) : ApiControllerBase
{
    /// <summary>
    /// Returns what ordering the cart to an address would cost. There is no price while something in the cart can't
    /// be ordered.
    /// </summary>
    [HttpGet("preview")]
    [ProducesResponseType<ApiResponse<OrderPreviewResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Preview([BindRequired] Guid addressId, CancellationToken cancellationToken) =>
        Success(await orders.PreviewAsync(currentUser.Id, addressId, cancellationToken), "What the order would cost");

    /// <summary>
    /// Orders everything in the cart, and empties it. Repeating the request with the same key returns the order that
    /// was already placed, with 200 instead of 201.
    /// </summary>
    /// <param name="idempotencyKey">A new GUID for every order the customer wants, kept while the request is retried.</param>
    /// <param name="request">Where the order goes, how it is paid and the total that the customer saw.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    [HttpPost]
    [ProducesResponseType<ApiResponse<OrderResponse>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ApiResponse<OrderResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Place(
        [FromHeader(Name = "Idempotency-Key"), BindRequired] Guid idempotencyKey,
        PlaceOrderRequest request,
        CancellationToken cancellationToken)
    {
        var placed = await orders.PlaceAsync(currentUser.Id, idempotencyKey, request, cancellationToken);
        return placed.IsNew
            ? CreatedResponse(nameof(Get), new { id = placed.Order.Id }, placed.Order, "The order was placed")
            : Success(placed.Order, "The order was already placed");
    }

    /// <summary>Lists the customer's orders, the newest first.</summary>
    [HttpGet("my-orders")]
    [ProducesResponseType<ApiResponse<PagedResult<OrderSummary>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAll(
        [FromQuery] MyOrdersQuery query, CancellationToken cancellationToken) =>
        Success(await orders.GetAllAsync(currentUser.Id, query, cancellationToken), "The orders");

    /// <summary>Cancels an order that the store isn't preparing yet.</summary>
    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType<ApiResponse<OrderResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(
        Guid id, CancelOrderRequest request, CancellationToken cancellationToken) =>
        Success(await orders.CancelAsync(currentUser.Id, id, request, cancellationToken), "The order was cancelled");

    /// <summary>
    /// Adds the items of an order to the cart, as far as they can still be bought. Returns the cart and what didn't
    /// fit.
    /// </summary>
    [HttpPost("{id:guid}/reorder")]
    [ProducesResponseType<ApiResponse<CartMergeResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Reorder(Guid id, CancellationToken cancellationToken) =>
        Success(await orders.ReorderAsync(currentUser.Id, id, cancellationToken), "The items are in the cart");

    /// <summary>Returns one of the customer's orders.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<ApiResponse<OrderResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Success(await orders.GetAsync(currentUser.Id, id, cancellationToken), "The order");
}
