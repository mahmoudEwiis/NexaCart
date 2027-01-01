using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexaCart.Application.Catalog;
using NexaCart.Application.Common.Models;

namespace NexaCart.API.Controllers;

[ApiVersion(1.0)]
[AllowAnonymous]
public sealed class ProductsController(IStoreProductService products) : ApiControllerBase
{
    /// <summary>Lists, searches, filters and sorts the products of the store.</summary>
    [HttpGet]
    [ProducesResponseType<ApiResponse<PagedResult<ProductSummary>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAll([FromQuery] ProductQuery query, CancellationToken cancellationToken) =>
        Success(await products.GetAllAsync(query, cancellationToken), "Products");

    /// <summary>Returns a product by its id.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<ApiResponse<ProductDetails>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Success(await products.GetAsync(id, cancellationToken), "The product");

    /// <summary>Returns a product by the readable part of its page's address.</summary>
    [HttpGet("slug/{slug}")]
    [ProducesResponseType<ApiResponse<ProductDetails>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetBySlug(string slug, CancellationToken cancellationToken) =>
        Success(await products.GetBySlugAsync(slug, cancellationToken), "The product");

    /// <summary>Returns up to 8 products from the same categories.</summary>
    [HttpGet("{id:guid}/related")]
    [ProducesResponseType<ApiResponse<IReadOnlyList<ProductSummary>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRelated(Guid id, CancellationToken cancellationToken) =>
        Success(await products.GetRelatedAsync(id, cancellationToken), "Related products");
}
