using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using NexaCart.API.Authorization;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Inventory;
using NexaCart.Application.Users;

namespace NexaCart.API.Controllers.Admin;

[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/admin/inventory")]
public sealed class AdminInventoryController(IInventoryService inventory) : AdminControllerBase
{
    /// <summary>Returns the stock of the variants that match the filters, those of the newest products first.</summary>
    [HttpGet]
    [HasPermission(Permissions.InventoryRead)]
    [ProducesResponseType<ApiResponse<PagedResult<InventoryItemResponse>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAll([FromQuery] InventoryQuery query, CancellationToken cancellationToken) =>
        Success(await inventory.GetAllAsync(query, cancellationToken), "Inventory");

    /// <summary>Returns what is for sale and is running out or has run out, the emptiest first.</summary>
    [HttpGet("low-stock")]
    [HasPermission(Permissions.InventoryRead)]
    [ProducesResponseType<ApiResponse<PagedResult<InventoryItemResponse>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetLowStock(
        [FromQuery] LowStockQuery query, CancellationToken cancellationToken) =>
        Success(await inventory.GetLowStockAsync(query, cancellationToken), "Low stock");

    /// <summary>Returns the stock changes that match the filters, the newest first.</summary>
    [HttpGet("transactions")]
    [HasPermission(Permissions.InventoryRead)]
    [ProducesResponseType<ApiResponse<PagedResult<InventoryTransactionResponse>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetTransactions(
        [FromQuery] InventoryTransactionQuery query, CancellationToken cancellationToken) =>
        Success(await inventory.GetTransactionsAsync(query, cancellationToken), "Stock changes");

    /// <summary>
    /// Returns what was added to and removed from the stock of a product on each of the last 30 days. Days without a
    /// change are left out.
    /// </summary>
    [HttpGet("products/{productId:guid}/activity")]
    [HasPermission(Permissions.InventoryRead)]
    [ProducesResponseType<ApiResponse<StockActivityResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetActivity(Guid productId, CancellationToken cancellationToken) =>
        Success(await inventory.GetActivityAsync(productId, cancellationToken), "Stock activity");

    /// <summary>
    /// Adds or removes stock: StockReceived, StockAdjustmentIncrease or StockAdjustmentDecrease. Reserved stock can't
    /// be removed.
    /// </summary>
    [HttpPost("adjustments")]
    [HasPermission(Permissions.InventoryAdjust)]
    [ProducesResponseType<ApiResponse<InventoryItemResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Adjust(StockAdjustmentRequest request, CancellationToken cancellationToken) =>
        Success(await inventory.AdjustAsync(request, cancellationToken), "The stock was changed");

    /// <summary>Sets the quantity at which a variant counts as running out.</summary>
    [HttpPut("{variantId:guid}/low-stock-threshold")]
    [HasPermission(Permissions.InventoryAdjust)]
    [ProducesResponseType<ApiResponse<InventoryItemResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetLowStockThreshold(
        Guid variantId, LowStockThresholdRequest request, CancellationToken cancellationToken) =>
        Success(await inventory.SetLowStockThresholdAsync(variantId, request, cancellationToken), "The threshold was saved");
}
