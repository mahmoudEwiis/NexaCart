using NexaCart.Application.Common.Models;

namespace NexaCart.Application.Reviews;

/// <summary>Decides which reviews are in the store.</summary>
public interface IReviewAdminService
{
    Task<PagedResult<AdminReviewResponse>> GetAllAsync(AdminReviewsQuery query, CancellationToken cancellationToken);

    Task<AdminReviewResponse> ApproveAsync(Guid id, ApproveReviewRequest request, CancellationToken cancellationToken);

    /// <summary>Also takes an approved review out of the store.</summary>
    Task<AdminReviewResponse> RejectAsync(Guid id, RejectReviewRequest request, CancellationToken cancellationToken);
}
