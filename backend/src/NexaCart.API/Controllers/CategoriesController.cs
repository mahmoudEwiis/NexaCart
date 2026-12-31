using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexaCart.Application.Catalog;
using NexaCart.Application.Common.Models;

namespace NexaCart.API.Controllers;

[ApiVersion(1.0)]
[AllowAnonymous]
public sealed class CategoriesController(ICategoryService categories) : ApiControllerBase
{
    /// <summary>Returns the top-level categories with their subcategories, in display order.</summary>
    [HttpGet]
    [ProducesResponseType<ApiResponse<IReadOnlyList<CategoryResponse>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) =>
        Success(await categories.GetTreeAsync(cancellationToken), "Categories");
}
