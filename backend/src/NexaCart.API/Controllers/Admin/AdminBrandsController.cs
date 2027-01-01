using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using NexaCart.API.Authorization;
using NexaCart.API.Common;
using NexaCart.Application.Catalog;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Users;

namespace NexaCart.API.Controllers.Admin;

[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/admin/brands")]
public sealed class AdminBrandsController(IBrandService brands) : AdminControllerBase
{
    /// <summary>Lists every brand by name, also for employees who only read products, to filter by it.</summary>
    [HttpGet]
    [HasPermission(Permissions.BrandsManage, Permissions.ProductsRead)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<AdminBrandResponse>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) =>
        Success(await brands.GetAllAsync(cancellationToken), "Brands");

    /// <summary>Returns one brand.</summary>
    [HttpGet("{id:guid}")]
    [HasPermission(Permissions.BrandsManage)]
    [ProducesResponseType<ApiResponse<AdminBrandResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Success(await brands.GetAsync(id, cancellationToken), "The brand");

    /// <summary>Adds a brand.</summary>
    [HttpPost]
    [HasPermission(Permissions.BrandsManage)]
    [ProducesResponseType<ApiResponse<AdminBrandResponse>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(BrandRequest request, CancellationToken cancellationToken)
    {
        var brand = await brands.CreateAsync(request, cancellationToken);
        return CreatedResponse(nameof(Get), new { id = brand.Id }, brand, "The brand was added");
    }

    /// <summary>Replaces every field of a brand, except the slug when it is left out.</summary>
    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.BrandsManage)]
    [ProducesResponseType<ApiResponse<AdminBrandResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(Guid id, BrandRequest request, CancellationToken cancellationToken) =>
        Success(await brands.UpdateAsync(id, request, cancellationToken), "The brand was saved");

    /// <summary>Replaces the logo. It can be a JPEG, PNG or WebP image of up to 10 MB.</summary>
    [HttpPut("{id:guid}/logo")]
    [HasPermission(Permissions.BrandsManage)]
    [ImageUpload]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<ApiResponse<AdminBrandResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetLogo(Guid id, IFormFile? file, CancellationToken cancellationToken) =>
        Success(await brands.SetLogoAsync(id, file.ToImageUpload(), cancellationToken), "The logo was saved");

    /// <summary>Removes the logo.</summary>
    [HttpDelete("{id:guid}/logo")]
    [HasPermission(Permissions.BrandsManage)]
    [ProducesResponseType<ApiResponse<AdminBrandResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveLogo(Guid id, CancellationToken cancellationToken) =>
        Success(await brands.RemoveLogoAsync(id, cancellationToken), "The logo was removed");

    /// <summary>Deletes a brand that has no products.</summary>
    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.BrandsManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await brands.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
