using NexaCart.Application.Common.Models;
using NexaCart.Application.Users;

namespace NexaCart.Application.Customers;

/// <summary>What employees see and do with the accounts of customers.</summary>
public interface ICustomerAdminService
{
    Task<PagedResult<CustomerSummary>> GetAllAsync(CustomersQuery query, CancellationToken cancellationToken);

    Task<CustomerResponse> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Lets a customer sign in, or not. Deactivating ends all sessions, but the orders go on. Repeating it changes
    /// nothing.
    /// </summary>
    Task<CustomerResponse> ChangeStatusAsync(
        Guid id, AccountStatusRequest request, CancellationToken cancellationToken);
}
