using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Catalog;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Reviews;
using NexaCart.Domain.Orders;
using NexaCart.Domain.Reviews;
using NexaCart.Infrastructure.Catalog;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Reviews;

internal sealed class ReviewService(ApplicationDbContext db, StoreProducts products) : IReviewService
{
    public async Task<PagedResult<ReviewResponse>> GetAllAsync(
        Guid productId, ProductReviewsQuery query, CancellationToken cancellationToken)
    {
        await EnsureVisibleAsync(productId, cancellationToken);
        var reviews = db.ProductReviews.Where(
            review => review.ProductId == productId && review.Status == ReviewStatus.Approved);

        var totalCount = await reviews.CountAsync(cancellationToken);
        var page = await reviews
            .OrderByDescending(review => review.CreatedAt)
            .ThenByDescending(review => review.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Join(
                db.Users,
                review => review.UserId,
                user => user.Id,
                (review, user) => new { review.Id, user.FullName, review.Rating, review.Comment, review.CreatedAt })
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .ToListAsync(cancellationToken);
        return new PagedResult<ReviewResponse>(
            [
                .. page.Select(row => new ReviewResponse(
                    row.Id, FirstName(row.FullName), row.Rating, row.Comment, row.CreatedAt))
            ],
            query.Page,
            query.PageSize,
            totalCount);
    }

    public async Task<MyReviewResponse> GetMineAsync(Guid userId, Guid productId, CancellationToken cancellationToken)
    {
        await EnsureVisibleAsync(productId, cancellationToken);
        var review = await Of(userId, productId)
            .Select(review => new OwnReviewResponse(review.Rating, review.Comment, review.Status, review.Answer))
            .SingleOrDefaultAsync(cancellationToken);
        return new MyReviewResponse(await HasReceivedAsync(userId, productId, cancellationToken), review);
    }

    public async Task<MyReviewResponse> CreateAsync(
        Guid userId, Guid productId, SaveReviewRequest request, CancellationToken cancellationToken)
    {
        await EnsureVisibleAsync(productId, cancellationToken);
        if (!await HasReceivedAsync(userId, productId, cancellationToken))
        {
            throw ReviewErrors.NotReceived();
        }

        if (await Of(userId, productId).AnyAsync(cancellationToken))
        {
            throw ReviewErrors.AlreadyWritten();
        }

        db.ProductReviews.Add(ProductReview.Write(productId, userId, request.Rating, Clean(request.Comment)));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicateIn("IX_ProductReviews_UserId_ProductId"))
        {
            throw ReviewErrors.AlreadyWritten(exception);
        }

        return await GetMineAsync(userId, productId, cancellationToken);
    }

    public async Task<MyReviewResponse> UpdateAsync(
        Guid userId, Guid productId, SaveReviewRequest request, CancellationToken cancellationToken)
    {
        await EnsureVisibleAsync(productId, cancellationToken);
        var review = await Of(userId, productId).SingleOrDefaultAsync(cancellationToken)
            ?? throw ReviewErrors.NotFound();
        review.Edit(request.Rating, Clean(request.Comment));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw ReviewErrors.Changed(exception);
        }

        return await GetMineAsync(userId, productId, cancellationToken);
    }

    public Task DeleteAsync(Guid userId, Guid productId, CancellationToken cancellationToken) =>
        Of(userId, productId).ExecuteDeleteAsync(cancellationToken);

    private IQueryable<ProductReview> Of(Guid userId, Guid productId) =>
        db.ProductReviews.Where(review => review.UserId == userId && review.ProductId == productId);

    private async Task EnsureVisibleAsync(Guid productId, CancellationToken cancellationToken)
    {
        if (!await products.Visible().AnyAsync(product => product.Id == productId, cancellationToken))
        {
            throw CatalogErrors.ProductNotFound();
        }
    }

    /// <summary>Any variant counts, also when the customer gave it back later.</summary>
    private Task<bool> HasReceivedAsync(Guid userId, Guid productId, CancellationToken cancellationToken) =>
        db.Orders
            .Where(order => order.UserId == userId && order.Status == OrderStatus.Delivered)
            .SelectMany(order => order.Items)
            .AnyAsync(
                item => db.ProductVariants.Any(
                    variant => variant.Id == item.ProductVariantId && variant.ProductId == productId),
                cancellationToken);

    private static string? Clean(string? comment) => string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();

    /// <summary>Everybody can read reviews, so they don't tell who exactly bought what.</summary>
    private static string FirstName(string fullName) =>
        fullName.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
}
