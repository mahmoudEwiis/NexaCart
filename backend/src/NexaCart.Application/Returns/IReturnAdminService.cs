using NexaCart.Application.Common.Models;

namespace NexaCart.Application.Returns;

/// <summary>What employees do with the returns of all customers.</summary>
public interface IReturnAdminService
{
    Task<PagedResult<AdminReturnResponse>> GetAllAsync(AdminReturnsQuery query, CancellationToken cancellationToken);

    Task<AdminReturnResponse> GetAsync(int id, CancellationToken cancellationToken);

    Task<AdminReturnResponse> ApproveAsync(int id, ApproveReturnRequest request, CancellationToken cancellationToken);

    Task<AdminReturnResponse> RejectAsync(int id, RejectReturnRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Records that the items arrived, and puts back into the stock what can be sold again: both or neither. Doesn't
    /// refund anything, because that needs another permission.
    /// </summary>
    Task<AdminReturnResponse> ReceiveAsync(int id, ReceiveReturnRequest request, CancellationToken cancellationToken);
}
