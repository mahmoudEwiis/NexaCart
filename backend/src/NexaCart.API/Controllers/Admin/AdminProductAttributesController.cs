using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using NexaCart.API.Authorization;
using NexaCart.Application.Catalog;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Users;

namespace NexaCart.API.Controllers.Admin;

/// <summary>The attributes, such as Color and Size, that variants can have.</summary>
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/admin/product-attributes")]
public sealed class AdminProductAttributesController(IProductAttributeService attributes) : AdminControllerBase
{
    /// <summary>Lists every attribute by name.</summary>
    [HttpGet]
    [HasPermission(Permissions.ProductsRead)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<ProductAttributeResponse>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) =>
        Success(await attributes.GetAllAsync(cancellationToken), "Attributes");

    /// <summary>Returns one attribute.</summary>
    [HttpGet("{id:guid}")]
    [HasPermission(Permissions.ProductsRead)]
    [ProducesResponseType<ApiResponse<ProductAttributeResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Success(await attributes.GetAsync(id, cancellationToken), "The attribute");

    /// <summary>Adds an attribute.</summary>
    [HttpPost]
    [HasPermission(Permissions.ProductsUpdate)]
    [ProducesResponseType<ApiResponse<ProductAttributeResponse>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(ProductAttributeRequest request, CancellationToken cancellationToken)
    {
        var attribute = await attributes.CreateAsync(request, cancellationToken);
        return CreatedResponse(nameof(Get), new { id = attribute.Id }, attribute, "The attribute was added");
    }

    /// <summary>Renames an attribute in every product that uses it.</summary>
    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.ProductsUpdate)]
    [ProducesResponseType<ApiResponse<ProductAttributeResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        Guid id, ProductAttributeRequest request, CancellationToken cancellationToken) =>
        Success(await attributes.UpdateAsync(id, request, cancellationToken), "The attribute was saved");

    /// <summary>Deletes an attribute that no variant uses.</summary>
    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.ProductsUpdate)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await attributes.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
