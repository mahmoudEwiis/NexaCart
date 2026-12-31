using FluentValidation;
using NexaCart.Application.Images;

namespace NexaCart.Application.Catalog;

/// <summary>Every method that changes the images returns all of them, in display order.</summary>
public interface IProductImageService
{
    /// <summary>Adds an image at the end. The first one becomes the primary image.</summary>
    Task<IReadOnlyList<ProductImageResponse>> AddAsync(
        int productId, ImageUpload upload, CancellationToken cancellationToken);

    Task<IReadOnlyList<ProductImageResponse>> SetPrimaryAsync(
        int productId, int imageId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ProductImageResponse>> SetOrderAsync(
        int productId, ProductImageOrderRequest request, CancellationToken cancellationToken);

    /// <summary>When it is the primary image, the first one left takes its place.</summary>
    Task<IReadOnlyList<ProductImageResponse>> DeleteAsync(
        int productId, int imageId, CancellationToken cancellationToken);
}

public sealed record ProductImageResponse(int Id, ImageResponse Image, bool IsPrimary);

/// <summary>The ids of all the product's images, in the new order.</summary>
public sealed record ProductImageOrderRequest(IReadOnlyList<int> ImageIds);

public sealed class ProductImageOrderRequestValidator : AbstractValidator<ProductImageOrderRequest>
{
    public ProductImageOrderRequestValidator() => RuleFor(request => request.ImageIds).NotEmpty();
}
