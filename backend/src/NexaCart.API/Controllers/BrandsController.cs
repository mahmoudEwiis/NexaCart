using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexaCart.Application.Catalog;
using NexaCart.Application.Common.Models;

namespace NexaCart.API.Controllers;

[ApiVersion(1.0)]
[AllowAnonymous]
public sealed class BrandsController(IBrandService brands) : ApiControllerBase
{
    /// <summary>Lists the brands by name.</summary>
    [HttpGet]
    [ProducesResponseType<ApiResponse<IReadOnlyList<BrandResponse>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) =>
        Success(await brands.GetActiveAsync(cancellationToken), "Brands");
}
