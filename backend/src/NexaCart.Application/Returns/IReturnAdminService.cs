using NexaCart.Application.Common.Models;

namespace NexaCart.Application.Returns;

/// <summary>What employees do with the returns of all customers.</summary>
public interface IReturnAdminService
{
    Task<PagedResult<AdminReturnResponse>> GetAllAsync(AdminReturnsQuery query, CancellationToken cancellationToken);

    /// <summary>Returns how many of the matching returns wait for each step.</summary>
    Task<AdminReturnCounts> CountAsync(AdminReturnCountsQuery query, CancellationToken cancellationToken);

    Task<AdminReturnResponse> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<AdminReturnResponse> ApproveAsync(Guid id, ApproveReturnRequest request, CancellationToken cancellationToken);

    Task<AdminReturnResponse> RejectAsync(Guid id, RejectReturnRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Records that the items arrived, and puts back into the stock what can be sold again: both or neither. Doesn't
    /// refund anything, because that needs another permission.
    /// </summary>
    Task<AdminReturnResponse> ReceiveAsync(Guid id, ReceiveReturnRequest request, CancellationToken cancellationToken);
}
