using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Auditing;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Reviews;
using NexaCart.Domain.Reviews;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Reviews;

internal sealed class ReviewAdminService(ApplicationDbContext db, IAuditLog audit) : IReviewAdminService
{
    public async Task<PagedResult<AdminReviewResponse>> GetAllAsync(
        AdminReviewsQuery query, CancellationToken cancellationToken)
    {
        var reviews = db.ProductReviews.AsQueryable();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            reviews = reviews.Where(review =>
                review.Comment!.Contains(search)
                || db.Products.Any(product => product.Id == review.ProductId
                    && (product.Name.Contains(search) || product.NameAr!.Contains(search)))
                || db.Users.Any(user => user.Id == review.UserId && user.FullName.Contains(search)));
        }

        if (query.Status is not null)
        {
            reviews = reviews.Where(review => review.Status == query.Status);
        }

        if (query.Rating is not null)
        {
            reviews = reviews.Where(review => review.Rating == query.Rating);
        }

        var totalCount = await reviews.CountAsync(cancellationToken);
        var page = await Read(reviews
                .OrderByDescending(review => review.CreatedAt)
                .ThenByDescending(review => review.Id)
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize))
            .ToListAsync(cancellationToken);
        return new PagedResult<AdminReviewResponse>(page, query.Page, query.PageSize, totalCount);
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
            review => review.Reject(string.IsNullOrWhiteSpace(request.Answer) ? null : request.Answer.Trim()),
            cancellationToken);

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
        audit.Record(auditAction, nameof(ProductReview), id, new { review.ProductId, review.Answer });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw ReviewErrors.Changed(exception);
        }

        return await Read(db.ProductReviews.Where(review => review.Id == id)).SingleOrDefaultAsync(cancellationToken)
            ?? throw ReviewErrors.NotFound();
    }

    private IQueryable<AdminReviewResponse> Read(IQueryable<ProductReview> reviews) =>
        from review in reviews
        join product in db.Products on review.ProductId equals product.Id
        join user in db.Users on review.UserId equals user.Id
        orderby review.CreatedAt descending, review.Id descending
        select new AdminReviewResponse(
            review.Id,
            new ReviewedProductResponse(product.Id, product.Name, product.NameAr, product.Slug),
            user.FullName,
            review.Rating,
            review.Comment,
            review.Status,
            review.Answer,
            review.CreatedAt,
            review.RowVersion);
}
