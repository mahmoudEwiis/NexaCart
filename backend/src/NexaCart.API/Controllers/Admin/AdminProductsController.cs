using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using NexaCart.API.Authorization;
using NexaCart.Application.Catalog;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Users;

namespace NexaCart.API.Controllers.Admin;

[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/admin/products")]
public sealed class AdminProductsController(IProductService products) : AdminControllerBase
{
    /// <summary>Returns the products that match the filters, the newest first.</summary>
    [HttpGet]
    [HasPermission(Permissions.ProductsRead)]
    [ProducesResponseType<ApiResponse<PagedResult<AdminProductSummary>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAll(
        [FromQuery] AdminProductQuery query, CancellationToken cancellationToken) =>
        Success(await products.GetAllAsync(query, cancellationToken), "Products");

    /// <summary>Returns one product with its variants.</summary>
    [HttpGet("{id:guid}")]
    [HasPermission(Permissions.ProductsRead)]
    [ProducesResponseType<ApiResponse<AdminProductResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Success(await products.GetAsync(id, cancellationToken), "The product");

    /// <summary>Adds a product with its variants. It is hidden from customers until it is published.</summary>
    [HttpPost]
    [HasPermission(Permissions.ProductsCreate)]
    [ProducesResponseType<ApiResponse<AdminProductResponse>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(ProductRequest request, CancellationToken cancellationToken)
    {
        var product = await products.CreateAsync(request, cancellationToken);
        return CreatedResponse(nameof(Get), new { id = product.Id }, product, "The product was added");
    }

    /// <summary>
    /// Replaces every field of a product, except the slug when it is left out. Variants that are left out are deleted.
    /// </summary>
    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.ProductsUpdate)]
    [ProducesResponseType<ApiResponse<AdminProductResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Update(
        Guid id, UpdateProductRequest request, CancellationToken cancellationToken) =>
        Success(await products.UpdateAsync(id, request, cancellationToken), "The product was saved");

    /// <summary>Publishes, hides, archives or restores a product.</summary>
    [HttpPatch("{id:guid}/status")]
    [HasPermission(Permissions.ProductsUpdate)]
    [ProducesResponseType<ApiResponse<AdminProductResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> SetStatus(
        Guid id, ProductStatusRequest request, CancellationToken cancellationToken) =>
        Success(await products.SetStatusAsync(id, request, cancellationToken), "The product was saved");

    /// <summary>Deletes a product and its variants. Archive it instead to keep it.</summary>
    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.ProductsDelete)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await products.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
