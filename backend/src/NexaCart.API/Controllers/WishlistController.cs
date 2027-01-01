using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using NexaCart.Application.Catalog;
using NexaCart.Application.Common.Interfaces;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Wishlists;

namespace NexaCart.API.Controllers;

/// <summary>The products the signed-in user saved for later.</summary>
[ApiVersion(1.0)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class WishlistController(IWishlistService wishlist, ICurrentUser currentUser) : ApiControllerBase
{
    /// <summary>Lists the saved products that are in the store, the last one saved first.</summary>
    [HttpGet]
    [ProducesResponseType<ApiResponse<PagedResult<ProductSummary>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAll([FromQuery] WishlistQuery query, CancellationToken cancellationToken) =>
        Success(await wishlist.GetAllAsync(currentUser.Id, query, cancellationToken), "Saved products");

    /// <summary>Returns the ids of all these products, to mark them in other lists.</summary>
    [HttpGet("ids")]
    [ProducesResponseType<ApiResponse<IReadOnlyList<Guid>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetProductIds(CancellationToken cancellationToken) =>
        Success(await wishlist.GetProductIdsAsync(currentUser.Id, cancellationToken), "The ids of the saved products");

    /// <summary>Saves a product. Repeating it changes nothing.</summary>
    [HttpPut("{productId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Add(Guid productId, CancellationToken cancellationToken)
    {
        await wishlist.AddAsync(currentUser.Id, productId, cancellationToken);
        return NoContent();
    }

    /// <summary>Removes a product, if it is there.</summary>
    [HttpDelete("{productId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Remove(Guid productId, CancellationToken cancellationToken)
    {
        await wishlist.RemoveAsync(currentUser.Id, productId, cancellationToken);
        return NoContent();
    }
}
