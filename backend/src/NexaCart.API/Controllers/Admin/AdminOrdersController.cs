using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using NexaCart.API.Authorization;
using NexaCart.Application.Common.Interfaces;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Orders;
using NexaCart.Application.Users;

namespace NexaCart.API.Controllers.Admin;

[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/admin/orders")]
public sealed class AdminOrdersController(IOrderAdminService orders, ICurrentUser currentUser) : AdminControllerBase
{
    /// <summary>Returns the orders that match the filters, the newest first.</summary>
    [HttpGet]
    [HasPermission(Permissions.OrdersRead)]
    [ProducesResponseType<ApiResponse<PagedResult<AdminOrderSummary>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAll(
        [FromQuery] AdminOrdersQuery query, CancellationToken cancellationToken) =>
        Success(await orders.GetAllAsync(query, cancellationToken), "The orders");

    /// <summary>Returns how many of the orders that match the filters wait for each step.</summary>
    [HttpGet("counts")]
    [HasPermission(Permissions.OrdersRead)]
    [ProducesResponseType<ApiResponse<AdminOrderCounts>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetCounts(
        [FromQuery] AdminOrderCountsQuery query, CancellationToken cancellationToken) =>
        Success(await orders.CountAsync(query, cancellationToken), "The number of orders");

    /// <summary>Returns an order with its customer, its history and what can be done with it.</summary>
    [HttpGet("{id:guid}")]
    [HasPermission(Permissions.OrdersRead)]
    [ProducesResponseType<ApiResponse<AdminOrderResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Success(await orders.GetAsync(id, cancellationToken), "The order");

    /// <summary>
    /// Moves an order to one of its next statuses. Shipping takes the stock, cancelling and returning give it back.
    /// </summary>
    [HttpPatch("{id:guid}/status")]
    [HasPermission(Permissions.OrdersUpdateStatus)]
    [ProducesResponseType<ApiResponse<AdminOrderResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ChangeStatus(
        Guid id, OrderStatusRequest request, CancellationToken cancellationToken) => Success(
        await orders.ChangeStatusAsync(id, currentUser.Id, request, cancellationToken), "The status was changed");

    /// <summary>Corrects the carrier and the tracking number of an order that is on its way.</summary>
    [HttpPut("{id:guid}/shipment")]
    [HasPermission(Permissions.OrdersUpdateStatus)]
    [ProducesResponseType<ApiResponse<AdminOrderResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SetShipment(
        Guid id, UpdateShipmentRequest request, CancellationToken cancellationToken) =>
        Success(await orders.SetShipmentAsync(id, request, cancellationToken), "The shipment was saved");

    /// <summary>Records that the store received the cash of a delivered order.</summary>
    [HttpPost("{id:guid}/cash-collection")]
    [HasPermission(Permissions.OrdersUpdateStatus)]
    [ProducesResponseType<ApiResponse<AdminOrderResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CollectPayment(
        Guid id, CollectPaymentRequest request, CancellationToken cancellationToken) =>
        Success(await orders.CollectPaymentAsync(id, request, cancellationToken), "The cash was recorded");
}
