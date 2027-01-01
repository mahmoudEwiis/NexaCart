using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Catalog;
using NexaCart.Application.Images;
using NexaCart.Domain.Catalog;
using NexaCart.Infrastructure.Images;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Catalog;

internal sealed class ProductImageService(ApplicationDbContext db, ImageStore images) : IProductImageService
{
    public async Task<IReadOnlyList<ProductImageResponse>> AddAsync(
        Guid productId, ImageUpload upload, CancellationToken cancellationToken)
    {
        // Before the work of processing the image. It is checked again under the lock.
        await EnsureCanAddAsync(productId, cancellationToken);
        await images.AddAsync("products", upload, key => ChangeAsync(productId, async ct =>
        {
            await EnsureCanAddAsync(productId, ct);
            var last = await Of(productId).MaxAsync(image => (int?)image.DisplayOrder, ct);
            db.ProductImages.Add(new ProductImage
            {
                ProductId = productId,
                ImageKey = key,
                IsPrimary = last is null,
                DisplayOrder = last + 1 ?? 0
            });
            return await db.SaveChangesAsync(ct);
        }, cancellationToken), cancellationToken);

        return await GetAsync(productId, cancellationToken);
    }

    public async Task<IReadOnlyList<ProductImageResponse>> SetPrimaryAsync(
        Guid productId, Guid imageId, CancellationToken cancellationToken)
    {
        await ChangeAsync(productId, async ct =>
        {
            await FindAsync(productId, imageId, ct);
            return await MakePrimaryAsync(productId, imageId, ct);
        }, cancellationToken);

        return await GetAsync(productId, cancellationToken);
    }

    public async Task<IReadOnlyList<ProductImageResponse>> SetOrderAsync(
        Guid productId, ProductImageOrderRequest request, CancellationToken cancellationToken)
    {
        await ChangeAsync(productId, async ct =>
        {
            var current = await Of(productId).ToDictionaryAsync(image => image.Id, ct);
            if (request.ImageIds.Count != current.Count || !current.Keys.ToHashSet().SetEquals(request.ImageIds))
            {
                throw CatalogErrors.ImagesChanged();
            }

            foreach (var (index, id) in request.ImageIds.Index())
            {
                current[id].DisplayOrder = index;
            }

            return await db.SaveChangesAsync(ct);
        }, cancellationToken);

        return await GetAsync(productId, cancellationToken);
    }

    public async Task<IReadOnlyList<ProductImageResponse>> DeleteAsync(
        Guid productId, Guid imageId, CancellationToken cancellationToken)
    {
        string? key = null;
        await ChangeAsync(productId, async ct =>
        {
            var image = await FindAsync(productId, imageId, ct);
            key = image.ImageKey;
            db.ProductImages.Remove(image);
            await db.SaveChangesAsync(ct);

            var next = image.IsPrimary ? await InOrder(productId).FirstOrDefaultAsync(ct) : null;
            return next is null ? 0 : await MakePrimaryAsync(productId, next.Id, ct);
        }, cancellationToken);

        await images.RemoveAsync(key);
        return await GetAsync(productId, cancellationToken);
    }

    private async Task<IReadOnlyList<ProductImageResponse>> GetAsync(
        Guid productId, CancellationToken cancellationToken)
    {
        var baseUrl = images.BaseUrl;
        return await InOrder(productId)
            .Select(image => new ProductImageResponse(
                image.Id, ImageResponse.From(baseUrl, image.ImageKey)!, image.IsPrimary))
            .ToListAsync(cancellationToken);
    }

    private IQueryable<ProductImage> Of(Guid productId) =>
        db.ProductImages.Where(image => image.ProductId == productId);

    private IOrderedQueryable<ProductImage> InOrder(Guid productId) =>
        Of(productId).OrderBy(image => image.DisplayOrder).ThenBy(image => image.Id);

    private async Task<ProductImage> FindAsync(Guid productId, Guid imageId, CancellationToken cancellationToken) =>
        await Of(productId).SingleOrDefaultAsync(image => image.Id == imageId, cancellationToken)
            ?? throw CatalogErrors.ImageNotFound();

    private async Task EnsureCanAddAsync(Guid productId, CancellationToken cancellationToken)
    {
        await EnsureProductExistsAsync(productId, cancellationToken);
        if (await Of(productId).CountAsync(cancellationToken) >= ProductRules.MaxImages)
        {
            throw CatalogErrors.TooManyImages();
        }
    }

    private async Task EnsureProductExistsAsync(Guid productId, CancellationToken cancellationToken)
    {
        if (!await db.Products.AnyAsync(product => product.Id == productId, cancellationToken))
        {
            throw CatalogErrors.ProductNotFound();
        }
    }

    /// <summary>Changes all the images in one statement, because the index allows one primary image at any moment.</summary>
    private Task<int> MakePrimaryAsync(Guid productId, Guid imageId, CancellationToken cancellationToken) =>
        Of(productId).ExecuteUpdateAsync(
            set => set.SetProperty(image => image.IsPrimary, image => image.Id == imageId), cancellationToken);

    /// <summary>
    /// Runs the changes to one product's images one after the other, so uploads at the same moment can't pass the
    /// limit or both become the primary image. The product's version stays the same: an open form can still be saved.
    /// </summary>
    private Task<int> ChangeAsync(
        Guid productId, Func<CancellationToken, Task<int>> change, CancellationToken cancellationToken) =>
        db.InTransactionAsync(async ct =>
        {
            await db.Database.ExecuteSqlAsync(
                $"SELECT 1 FROM [Products] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {productId}", ct);
            await EnsureProductExistsAsync(productId, ct);
            return await change(ct);
        }, cancellationToken);
}
