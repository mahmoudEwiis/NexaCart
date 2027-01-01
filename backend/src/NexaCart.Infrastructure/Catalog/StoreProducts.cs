using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Catalog;
using NexaCart.Application.Images;
using NexaCart.Domain.Catalog;
using NexaCart.Domain.Reviews;
using NexaCart.Infrastructure.Images;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Catalog;

/// <summary>Which products customers can see, and how lists show them.</summary>
internal sealed class StoreProducts(ApplicationDbContext db, ImageStore images)
{
    public IQueryable<Product> Visible() => db.Products
        .AsNoTracking()
        .Where(product => product.IsActive
            && product.IsPublished
            && product.Variants.Any(variant => variant.IsActive));

    public Expression<Func<Product, ProductSummary>> ToSummary()
    {
        var baseUrl = images.BaseUrl;
        return product => new ProductSummary(
            product.Id,
            product.Name,
            product.NameAr,
            product.Slug,
            ImageResponse.From(
                baseUrl,
                product.Images.Where(image => image.IsPrimary).Select(image => image.ImageKey).FirstOrDefault()),
            db.Brands
                .Where(brand => brand.Id == product.BrandId && brand.IsActive)
                .Select(brand => new CatalogLink(brand.Id, brand.Name, brand.NameAr, brand.Slug))
                .FirstOrDefault(),
            product.Variants.Where(variant => variant.IsActive).Min(variant => variant.Price),
            product.Variants.Where(variant => variant.IsActive).Max(variant => variant.Price),
            product.Variants
                .Where(variant => variant.IsActive)
                .OrderBy(variant => variant.Price)
                .ThenBy(variant => variant.DisplayOrder)
                .Select(variant => variant.CompareAtPrice)
                .FirstOrDefault(),
            product.Variants.Any(variant =>
                variant.IsActive && variant.Stock!.OnHandQuantity > variant.Stock.ReservedQuantity),
            product.Variants.Count(variant => variant.IsActive) == 1
                ? product.Variants.Where(variant => variant.IsActive).Select(variant => (Guid?)variant.Id).FirstOrDefault()
                : null,
            (double?)Math.Round(
                db.ProductReviews
                    .Where(review => review.ProductId == product.Id && review.Status == ReviewStatus.Approved)
                    .Average(review => (double?)review.Rating)!.Value,
                1),
            db.ProductReviews.Count(review =>
                review.ProductId == product.Id && review.Status == ReviewStatus.Approved));
    }
}
