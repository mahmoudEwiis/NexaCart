using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using NexaCart.API.Authorization;
using NexaCart.API.Common;
using NexaCart.Application.Catalog;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Users;

namespace NexaCart.API.Controllers.Admin;

/// <summary>Every action returns all the images of the product, in display order.</summary>
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/admin/products/{productId:guid}/images")]
[HasPermission(Permissions.ProductsUpdate)]
[ProducesResponseType<ApiResponse<IReadOnlyList<ProductImageResponse>>>(StatusCodes.Status200OK)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
public sealed class AdminProductImagesController(IProductImageService images) : AdminControllerBase
{
    /// <summary>Adds a JPEG, PNG or WebP image of up to 10 MB. The first one becomes the primary image.</summary>
    [HttpPost]
    [ImageUpload]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Add(Guid productId, IFormFile? file, CancellationToken cancellationToken) =>
        Success(await images.AddAsync(productId, file.ToImageUpload(), cancellationToken), "The image was added");

    /// <summary>Makes this the image shown in lists.</summary>
    [HttpPut("{imageId:guid}/primary")]
    public async Task<IActionResult> SetPrimary(Guid productId, Guid imageId, CancellationToken cancellationToken) =>
        Success(await images.SetPrimaryAsync(productId, imageId, cancellationToken), "The primary image was changed");

    /// <summary>Arranges the images. Send the ids of all of them.</summary>
    [HttpPut("order")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SetOrder(
        Guid productId, ProductImageOrderRequest request, CancellationToken cancellationToken) =>
        Success(await images.SetOrderAsync(productId, request, cancellationToken), "The images were arranged");

    /// <summary>Deletes an image. After the primary one, the first image left takes its place.</summary>
    [HttpDelete("{imageId:guid}")]
    public async Task<IActionResult> Delete(Guid productId, Guid imageId, CancellationToken cancellationToken) =>
        Success(await images.DeleteAsync(productId, imageId, cancellationToken), "The image was deleted");
}
