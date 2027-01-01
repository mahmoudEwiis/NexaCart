using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Auditing;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Images;
using NexaCart.Application.Reviews;
using NexaCart.Domain.Orders;
using NexaCart.Domain.Reviews;
using NexaCart.Infrastructure.Images;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Reviews;

internal sealed class ReviewAdminService(ApplicationDbContext db, ImageStore images, IAuditLog audit)
    : IReviewAdminService
{
    public async Task<PagedResult<AdminReviewResponse>> GetAllAsync(
        AdminReviewsQuery query, CancellationToken cancellationToken)
    {
        var reviews = Find(query.Search, query.Rating);
        if (query.Status is not null)
        {
            reviews = reviews.Where(review => review.Status == query.Status);
        }

        var totalCount = await reviews.CountAsync(cancellationToken);
        var page = await ReadAsync(
            reviews
                .OrderByDescending(review => review.CreatedAt)
                .ThenByDescending(review => review.Id)
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize),
            cancellationToken);
        return new PagedResult<AdminReviewResponse>(page, query.Page, query.PageSize, totalCount);
    }

    public async Task<AdminReviewCounts> CountAsync(AdminReviewCountsQuery query, CancellationToken cancellationToken)
    {
        var counts = await Find(query.Search, query.Rating)
            .GroupBy(review => review.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.Status, group => group.Count, cancellationToken);
        return new AdminReviewCounts(
            counts.GetValueOrDefault(ReviewStatus.Pending),
            counts.GetValueOrDefault(ReviewStatus.Approved),
            counts.GetValueOrDefault(ReviewStatus.Rejected));
    }

    public Task<AdminReviewResponse> ApproveAsync(
        Guid id, ApproveReviewRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(
            id, request.Version, AuditActions.ReviewApproved, review => review.Approve(), cancellationToken);

    public Task<AdminReviewResponse> RejectAsync(
        Guid id, RejectReviewRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(
            id,
            request.Version,
            AuditActions.ReviewRejected,
            review => review.Reject(Clean(request.Answer)),
            cancellationToken);

    public Task<ReviewsDecidedResponse> ApproveAllAsync(
        ApproveReviewsRequest request, CancellationToken cancellationToken) =>
        ChangeAllAsync(
            request.Reviews,
            ReviewStatus.Approved,
            AuditActions.ReviewApproved,
            review => review.Approve(),
            cancellationToken);

    public Task<ReviewsDecidedResponse> RejectAllAsync(
        RejectReviewsRequest request, CancellationToken cancellationToken)
    {
        var answer = Clean(request.Answer);
        return ChangeAllAsync(
            request.Reviews,
            ReviewStatus.Rejected,
            AuditActions.ReviewRejected,
            review => review.Reject(answer),
            cancellationToken);
    }

    /// <summary>Changes those that are still as the employee read them. One that changes right now stops them all.</summary>
    private async Task<ReviewsDecidedResponse> ChangeAllAsync(
        IReadOnlyList<ReadReview> read,
        ReviewStatus status,
        string auditAction,
        Action<ProductReview> change,
        CancellationToken cancellationToken)
    {
        var versions = read.ToDictionary(review => review.Id, review => review.Version);
        var ids = versions.Keys.ToList();
        var reviews = (await db.ProductReviews.Where(review => ids.Contains(review.Id)).ToListAsync(cancellationToken))
            .Where(review => review.Status != status
                && review.RowVersion.AsSpan().SequenceEqual(versions[review.Id]))
            .ToList();
        foreach (var review in reviews)
        {
            change(review);
            Record(auditAction, review);
        }

        await SaveAsync(cancellationToken);
        return new ReviewsDecidedResponse(reviews.Count, read.Count - reviews.Count);
    }

    /// <summary>Changes the review that the employee read, or nothing.</summary>
    private async Task<AdminReviewResponse> ChangeAsync(
        Guid id, byte[] version, string auditAction, Action<ProductReview> change, CancellationToken cancellationToken)
    {
        var review = await db.ProductReviews.SingleOrDefaultAsync(review => review.Id == id, cancellationToken)
            ?? throw ReviewErrors.NotFound();
        if (!review.RowVersion.AsSpan().SequenceEqual(version))
        {
            throw ReviewErrors.Changed();
        }

        change(review);
        Record(auditAction, review);
        await SaveAsync(cancellationToken);
        return (await ReadAsync(db.ProductReviews.Where(review => review.Id == id), cancellationToken))
            .SingleOrDefault() ?? throw ReviewErrors.NotFound();
    }

    private void Record(string auditAction, ProductReview review) =>
        audit.Record(auditAction, nameof(ProductReview), review.Id, new { review.ProductId, review.Answer });

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw ReviewErrors.Changed(exception);
        }
    }

    private static string? Clean(string? answer) => string.IsNullOrWhiteSpace(answer) ? null : answer.Trim();

    private IQueryable<ProductReview> Find(string? search, int? rating)
    {
        var reviews = db.ProductReviews.AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();
            reviews = reviews.Where(review =>
                review.Comment!.Contains(search)
                || db.Products.Any(product => product.Id == review.ProductId
                    && (product.Name.Contains(search) || product.NameAr!.Contains(search)))
                || db.Users.Any(user => user.Id == review.UserId && user.FullName.Contains(search)));
        }

        return rating is null ? reviews : reviews.Where(review => review.Rating == rating);
    }

    private async Task<List<AdminReviewResponse>> ReadAsync(
        IQueryable<ProductReview> reviews, CancellationToken cancellationToken)
    {
        var rows = await (
            from review in reviews
            join product in db.Products on review.ProductId equals product.Id
            join user in db.Users on review.UserId equals user.Id
            orderby review.CreatedAt descending, review.Id descending
            select new
            {
                Review = review,
                Product = new { product.Id, product.Name, product.NameAr, product.Slug },
                ImageKey = product.Images
                    .Where(image => image.IsPrimary)
                    .Select(image => image.ImageKey)
                    .FirstOrDefault(),
                CustomerName = user.FullName,
                OrderId = db.Orders
                    .Where(order => order.UserId == review.UserId
                        && order.Status == OrderStatus.Delivered
                        && order.Items.Any(item => db.ProductVariants.Any(variant =>
                            variant.Id == item.ProductVariantId && variant.ProductId == review.ProductId)))
                    .OrderByDescending(order => order.CreatedAt)
                    .Select(order => (Guid?)order.Id)
                    .FirstOrDefault()
            }).AsNoTracking().ToListAsync(cancellationToken);
        return
        [
            .. rows.Select(row => new AdminReviewResponse(
                row.Review.Id,
                new ReviewedProductResponse(
                    row.Product.Id,
                    row.Product.Name,
                    row.Product.NameAr,
                    row.Product.Slug,
                    ImageResponse.From(images.BaseUrl, row.ImageKey)),
                row.CustomerName,
                row.Review.Rating,
                row.Review.Comment,
                row.Review.Status,
                row.Review.Answer,
                row.OrderId,
                row.Review.CreatedAt,
                row.Review.RowVersion))
        ];
    }
}
