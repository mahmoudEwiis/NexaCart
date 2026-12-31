using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Auditing;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Inventory;
using NexaCart.Application.Orders;
using NexaCart.Domain.Orders;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Orders;

internal sealed class OrderAdminService(
    ApplicationDbContext db, OrderReader reader, IOrderStock stock, IAuditLog audit, TimeProvider clock)
    : IOrderAdminService
{
    public async Task<PagedResult<AdminOrderSummary>> GetAllAsync(
        AdminOrdersQuery query, CancellationToken cancellationToken)
    {
        var rows =
            from order in db.Orders
            join customer in db.Users on order.UserId equals customer.Id
            select new { Order = order, Customer = customer };

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            rows = rows.Where(row =>
                row.Order.Number.Contains(search)
                || row.Customer.FullName.Contains(search)
                || row.Customer.Email!.Contains(search)
                || row.Customer.PhoneNumber!.Contains(search)
                || row.Order.Address.RecipientName.Contains(search)
                || row.Order.Address.PhoneNumber.Contains(search));
        }

        if (query.Status is not null)
        {
            rows = rows.Where(row => row.Order.Status == query.Status);
        }

        if (query.CashDue)
        {
            rows = rows.Where(row => row.Order.Status == OrderStatus.Delivered
                && row.Order.PaymentMethod == PaymentMethod.CashOnDelivery
                && row.Order.PaidAt == null);
        }

        if (query.FromDate is not null)
        {
            rows = rows.Where(row => row.Order.CreatedAt >= query.FromDate);
        }

        if (query.ToDate is not null)
        {
            rows = rows.Where(row => row.Order.CreatedAt < query.ToDate);
        }

        var totalCount = await rows.CountAsync(cancellationToken);
        var page = await rows
            .OrderByDescending(row => row.Order.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(row => new AdminOrderSummary(
                row.Order.Id,
                row.Order.Number,
                row.Order.Status,
                row.Order.PaymentMethod,
                row.Order.PaidAt != null,
                row.Customer.FullName,
                row.Order.Address.GovernorateName,
                row.Order.Address.GovernorateNameAr,
                row.Order.Items.Sum(item => item.Quantity),
                row.Order.GrandTotal,
                row.Order.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PagedResult<AdminOrderSummary>(page, query.Page, query.PageSize, totalCount);
    }

    public async Task<AdminOrderResponse> GetAsync(int id, CancellationToken cancellationToken)
    {
        var order = await OrderReader.FindAsync(db.Orders, id, cancellationToken);
        var customer = await db.Users
            .Where(user => user.Id == order.UserId)
            .Select(user => new OrderCustomerResponse(user.Id, user.FullName, user.Email, user.PhoneNumber))
            .SingleAsync(cancellationToken);
        var userIds = order.History.Select(step => step.ChangedByUserId).Distinct().ToList();
        var names = await db.Users
            .Where(user => userIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.FullName, cancellationToken);

        return new AdminOrderResponse(
            await reader.ToResponseAsync(order, cancellationToken),
            customer,
            [
                .. order.History.OrderBy(step => step.Id).Select(step => new AdminOrderStepResponse(
                    step.NewStatus,
                    step.Note,
                    step.ChangedByUserId is { } userId ? names[userId] : null,
                    step.CreatedAt))
            ],
            order.PaidAt,
            OrderLifecycle.NextFor(order.Status, order.PaymentMethod, OrderActor.Employee),
            order.CanCollectPayment,
            order.RowVersion);
    }

    public Task<AdminOrderResponse> ChangeStatusAsync(
        int id, int employeeId, OrderStatusRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(id, request.Version, async (order, ct) =>
        {
            var effect = order.ChangeStatus(
                request.Status!.Value, OrderActor.Employee, employeeId, Clean(request.Note), clock.GetUtcNow());
            if (request is { Status: OrderStatus.Shipped, Shipment: { } shipment })
            {
                order.SetShipment(ToShipment(shipment));
            }

            // Locks the order, so only one of two changes at the same moment gets to the stock.
            await db.SaveChangesAsync(ct);
            await (effect switch
            {
                OrderStockEffect.Release => stock.ReleaseAsync(id, ct),
                OrderStockEffect.Deduct => stock.DeductAsync(id, ct),
                OrderStockEffect.Restock => stock.RestockAsync(id, ct),
                _ => Task.CompletedTask
            });
        }, cancellationToken);

    public Task<AdminOrderResponse> SetShipmentAsync(
        int id, UpdateShipmentRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(id, request.Version, (order, ct) =>
        {
            var old = order.Shipment;
            var shipment = ToShipment(request.Shipment);
            order.SetShipment(shipment);
            audit.Record(AuditActions.OrderShipmentChanged, nameof(Order), id, new { order.Number, old, shipment });
            return db.SaveChangesAsync(ct);
        }, cancellationToken);

    public Task<AdminOrderResponse> CollectPaymentAsync(
        int id, CollectPaymentRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(id, request.Version, (order, ct) =>
        {
            order.CollectPayment(clock.GetUtcNow());
            audit.Record(AuditActions.OrderCashCollected, nameof(Order), id, new { order.Number, order.GrandTotal });
            return db.SaveChangesAsync(ct);
        }, cancellationToken);

    /// <summary>Changes the order that the employee saw, or nothing.</summary>
    private async Task<AdminOrderResponse> ChangeAsync(
        int id, byte[] version, Func<Order, CancellationToken, Task> change, CancellationToken cancellationToken)
    {
        try
        {
            await db.InTransactionAsync(async ct =>
            {
                var order = await db.Orders.SingleOrDefaultAsync(stored => stored.Id == id, ct)
                    ?? throw OrderErrors.NotFound();
                if (!order.RowVersion.AsSpan().SequenceEqual(version))
                {
                    throw OrderErrors.Changed();
                }

                await change(order, ct);
                return id;
            }, cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw OrderErrors.Changed(exception);
        }

        return await GetAsync(id, cancellationToken);
    }

    private static OrderShipment ToShipment(ShipmentRequest request) => new()
    {
        CarrierName = request.CarrierName.Trim(),
        TrackingNumber = Clean(request.TrackingNumber)
    };

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
