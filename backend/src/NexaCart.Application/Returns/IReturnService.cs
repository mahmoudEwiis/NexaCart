using NexaCart.Application.Common.Models;

namespace NexaCart.Application.Returns;

/// <summary>The returns of one customer. Every method only sees that customer's orders.</summary>
public interface IReturnService
{
    /// <summary>
    /// Asks the store to take something back. Possible for some days after the delivery, for pieces that aren't in
    /// another return, and once at a time.
    /// </summary>
    Task<ReturnResponse> CreateAsync(int userId, CreateReturnRequest request, CancellationToken cancellationToken);

    Task<PagedResult<ReturnResponse>> GetAllAsync(
        int userId, MyReturnsQuery query, CancellationToken cancellationToken);

    Task<ReturnResponse> GetAsync(int userId, int id, CancellationToken cancellationToken);

    /// <summary>Keeps the items after all, as long as the store doesn't have them.</summary>
    Task<ReturnResponse> CancelAsync(int userId, int id, CancellationToken cancellationToken);
}
