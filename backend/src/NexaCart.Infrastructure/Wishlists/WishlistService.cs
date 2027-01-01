using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Catalog;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Wishlists;
using NexaCart.Domain.Wishlists;
using NexaCart.Infrastructure.Catalog;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Wishlists;

internal sealed class WishlistService(ApplicationDbContext db, StoreProducts products, TimeProvider clock)
    : IWishlistService
{
    public async Task<PagedResult<ProductSummary>> GetAllAsync(
        Guid userId, WishlistQuery query, CancellationToken cancellationToken)
    {
        var saved = Of(userId).Join(
            products.Visible(),
            item => item.ProductId,
            product => product.Id,
            (item, product) => new { item.CreatedAt, Product = product });

        var totalCount = await saved.CountAsync(cancellationToken);
        var page = await saved
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Product.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(row => row.Product)
            .Select(products.ToSummary())
            .ToListAsync(cancellationToken);

        return new PagedResult<ProductSummary>(page, query.Page, query.PageSize, totalCount);
    }

    public async Task<IReadOnlyList<Guid>> GetProductIdsAsync(Guid userId, CancellationToken cancellationToken) =>
        await Of(userId)
            .Where(item => products.Visible().Any(product => product.Id == item.ProductId))
            .Select(item => item.ProductId)
            .Order()
            .ToListAsync(cancellationToken);

    public async Task AddAsync(Guid userId, Guid productId, CancellationToken cancellationToken)
    {
        try
        {
            await db.InTransactionAsync(async ct =>
            {
                // Two requests at the same moment can't pass the limit or save the product twice.
                await db.LockAsync($"wishlist-{userId}", ct);
                if (await Of(userId).AnyAsync(item => item.ProductId == productId, ct))
                {
                    return 0;
                }

                if (!await products.Visible().AnyAsync(product => product.Id == productId, ct))
                {
                    throw CatalogErrors.ProductNotFound();
                }

                if (await Of(userId).CountAsync(ct) >= WishlistRules.MaxItems)
                {
                    throw WishlistErrors.Full();
                }

                db.WishlistItems.Add(new WishlistItem
                {
                    UserId = userId,
                    ProductId = productId,
                    CreatedAt = clock.GetUtcNow()
                });
                return await db.SaveChangesAsync(ct);
            }, cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsForeignKeyViolation())
        {
            // An employee deleted the product at the same moment.
            throw CatalogErrors.ProductNotFound();
        }
    }

    public Task RemoveAsync(Guid userId, Guid productId, CancellationToken cancellationToken) =>
        Of(userId).Where(item => item.ProductId == productId).ExecuteDeleteAsync(cancellationToken);

    private IQueryable<WishlistItem> Of(Guid userId) => db.WishlistItems.Where(item => item.UserId == userId);
}
