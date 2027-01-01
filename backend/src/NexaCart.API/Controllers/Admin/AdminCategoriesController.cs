using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using NexaCart.API.Authorization;
using NexaCart.API.Common;
using NexaCart.Application.Catalog;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Users;

namespace NexaCart.API.Controllers.Admin;

[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/admin/categories")]
public sealed class AdminCategoriesController(ICategoryService categories) : AdminControllerBase
{
    /// <summary>
    /// Lists every category in display order, also for employees who only read products, to filter by it. The parentId
    /// says where each one belongs.
    /// </summary>
    [HttpGet]
    [HasPermission(Permissions.CategoriesManage, Permissions.ProductsRead)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<AdminCategoryResponse>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) =>
        Success(await categories.GetAllAsync(cancellationToken), "Categories");

    /// <summary>Returns one category.</summary>
    [HttpGet("{id:guid}")]
    [HasPermission(Permissions.CategoriesManage)]
    [ProducesResponseType<ApiResponse<AdminCategoryResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Success(await categories.GetAsync(id, cancellationToken), "The category");

    /// <summary>Adds a category.</summary>
    [HttpPost]
    [HasPermission(Permissions.CategoriesManage)]
    [ProducesResponseType<ApiResponse<AdminCategoryResponse>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(CategoryRequest request, CancellationToken cancellationToken)
    {
        var category = await categories.CreateAsync(request, cancellationToken);
        return CreatedResponse(nameof(Get), new { id = category.Id }, category, "The category was added");
    }

    /// <summary>Replaces every field of a category, except the slug when it is left out.</summary>
    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.CategoriesManage)]
    [ProducesResponseType<ApiResponse<AdminCategoryResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Update(Guid id, CategoryRequest request, CancellationToken cancellationToken) =>
        Success(await categories.UpdateAsync(id, request, cancellationToken), "The category was saved");

    /// <summary>Replaces the image. It can be a JPEG, PNG or WebP image of up to 10 MB.</summary>
    [HttpPut("{id:guid}/image")]
    [HasPermission(Permissions.CategoriesManage)]
    [ImageUpload]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<ApiResponse<AdminCategoryResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetImage(Guid id, IFormFile? file, CancellationToken cancellationToken) =>
        Success(await categories.SetImageAsync(id, file.ToImageUpload(), cancellationToken), "The image was saved");

    /// <summary>Removes the image.</summary>
    [HttpDelete("{id:guid}/image")]
    [HasPermission(Permissions.CategoriesManage)]
    [ProducesResponseType<ApiResponse<AdminCategoryResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveImage(Guid id, CancellationToken cancellationToken) =>
        Success(await categories.RemoveImageAsync(id, cancellationToken), "The image was removed");

    /// <summary>Deletes a category that has no subcategories or products.</summary>
    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.CategoriesManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await categories.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
