using NexaCart.Application.Common.Models;

namespace NexaCart.Application.Orders;

/// <summary>What employees do with the orders of all customers.</summary>
public interface IOrderAdminService
{
    Task<PagedResult<AdminOrderSummary>> GetAllAsync(AdminOrdersQuery query, CancellationToken cancellationToken);

    /// <summary>Returns how many of the matching orders wait for each step.</summary>
    Task<AdminOrderCounts> CountAsync(AdminOrderCountsQuery query, CancellationToken cancellationToken);

    Task<AdminOrderResponse> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Moves the order on, together with its stock: both or neither.</summary>
    Task<AdminOrderResponse> ChangeStatusAsync(
        Guid id, Guid employeeId, OrderStatusRequest request, CancellationToken cancellationToken);

    /// <summary>Corrects who brings an order that is on its way.</summary>
    Task<AdminOrderResponse> SetShipmentAsync(
        Guid id, UpdateShipmentRequest request, CancellationToken cancellationToken);

    /// <summary>Records that the store has the cash of a delivered order.</summary>
    Task<AdminOrderResponse> CollectPaymentAsync(
        Guid id, CollectPaymentRequest request, CancellationToken cancellationToken);
}
