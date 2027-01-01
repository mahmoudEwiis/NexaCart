using NexaCart.Application.Common.Models;

namespace NexaCart.Application.Reviews;

/// <summary>The reviews on the page of a product, and the one that a customer writes there.</summary>
public interface IReviewService
{
    /// <summary>Returns only the approved ones.</summary>
    Task<PagedResult<ReviewResponse>> GetAllAsync(
        Guid productId, ProductReviewsQuery query, CancellationToken cancellationToken);

    Task<MyReviewResponse> GetMineAsync(Guid userId, Guid productId, CancellationToken cancellationToken);

    Task<MyReviewResponse> CreateAsync(
        Guid userId, Guid productId, SaveReviewRequest request, CancellationToken cancellationToken);

    /// <summary>A changed review leaves the store until an employee approves it again.</summary>
    Task<MyReviewResponse> UpdateAsync(
        Guid userId, Guid productId, SaveReviewRequest request, CancellationToken cancellationToken);

    Task DeleteAsync(Guid userId, Guid productId, CancellationToken cancellationToken);
}
