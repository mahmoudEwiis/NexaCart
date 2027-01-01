using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Auditing;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Orders;
using NexaCart.Application.Payments;
using NexaCart.Domain.Orders;
using NexaCart.Domain.Payments;
using NexaCart.Infrastructure.Identity;
using NexaCart.Infrastructure.Payments;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Orders;

internal sealed class OrderAdminService(
    ApplicationDbContext db,
    OrderReader reader,
    OrderEffects effects,
    RefundService refunds,
    IAuditLog audit,
    TimeProvider clock) : IOrderAdminService
{
    public async Task<PagedResult<AdminOrderSummary>> GetAllAsync(
        AdminOrdersQuery query, CancellationToken cancellationToken)
    {
        var rows = Find(query);
        var totalCount = await rows.CountAsync(cancellationToken);
        var page = await rows
            .OrderByDescending(row => row.Order.CreatedAt)
            .ThenByDescending(row => row.Order.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(row => new AdminOrderSummary(
                row.Order.Id,
                row.Order.Number,
                row.Order.Status,
                row.Order.PaymentMethod,
                row.Order.PaidAt != null,
                row.Customer.Id,
                row.Customer.FullName,
                row.Customer.PhoneNumber ?? row.Order.Address.PhoneNumber,
                row.Order.Address.GovernorateName,
                row.Order.Address.GovernorateNameAr,
                row.Order.Items.Sum(item => item.Quantity),
                row.Order.GrandTotal,
                row.Order.CreatedAt,
                row.Order.Shipment == null
                    ? null
                    : new ShipmentResponse(row.Order.Shipment.CarrierName, row.Order.Shipment.TrackingNumber),
                OrderLifecycle.NextFor(row.Order.Status, row.Order.PaymentMethod, OrderActor.Employee),
                row.Order.Status == OrderStatus.Delivered
                    && row.Order.PaymentMethod == PaymentMethod.CashOnDelivery
                    && row.Order.PaidAt == null,
                row.Order.RowVersion))
            .ToListAsync(cancellationToken);

        return new PagedResult<AdminOrderSummary>(page, query.Page, query.PageSize, totalCount);
    }

    public async Task<AdminOrderCounts> CountAsync(
        AdminOrderCountsQuery query, CancellationToken cancellationToken)
    {
        var all = new AdminOrdersQuery
        {
            Search = query.Search,
            PaymentMethod = query.PaymentMethod,
            FromDate = query.FromDate,
            ToDate = query.ToDate
        };
        return new AdminOrderCounts(
            await CountAsync(all with
            {
                Status = OrderStatus.Pending,
                PaymentMethod = PaymentMethod.CashOnDelivery
            }),
            await CountAsync(all with { Status = OrderStatus.Confirmed }),
            await CountAsync(all with { Status = OrderStatus.Processing }),
            await CountAsync(all with { Status = OrderStatus.Shipped }),
            await CountAsync(all with { CashDue = true, PaymentMethod = null }),
            await CountAsync(all with { RefundDue = true }));

        Task<int> CountAsync(AdminOrdersQuery filter) => Find(filter).CountAsync(cancellationToken);
    }

    public async Task<AdminOrderResponse> GetAsync(Guid id, CancellationToken cancellationToken)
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
                .. order.History.OrderBy(step => step.CreatedAt).Select(step => new AdminOrderStepResponse(
                    step.NewStatus,
                    step.Note,
                    step.ChangedByUserId is { } userId ? names[userId] : null,
                    step.CreatedAt))
            ],
            order.PaidAt,
            OrderLifecycle.NextFor(order.Status, order.PaymentMethod, OrderActor.Employee),
            order.CanCollectPayment,
            await GetPaymentsAsync(id, cancellationToken),
            order.RowVersion);
    }

    public Task<AdminOrderResponse> ChangeStatusAsync(
        Guid id, Guid employeeId, OrderStatusRequest request, CancellationToken cancellationToken) =>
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
            await effects.ApplyAsync(order, effect, ct);
        }, cancellationToken);

    public Task<AdminOrderResponse> SetShipmentAsync(
        Guid id, UpdateShipmentRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(id, request.Version, (order, ct) =>
        {
            var old = order.Shipment;
            var shipment = ToShipment(request.Shipment);
            order.SetShipment(shipment);
            audit.Record(AuditActions.OrderShipmentChanged, nameof(Order), id, new { order.Number, old, shipment });
            return db.SaveChangesAsync(ct);
        }, cancellationToken);

    public Task<AdminOrderResponse> CollectPaymentAsync(
        Guid id, CollectPaymentRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(id, request.Version, (order, ct) =>
        {
            var now = clock.GetUtcNow();
            order.CollectPayment(now);
            if (order.GrandTotal > 0)
            {
                db.Payments.Add(Payment.Collect(id, order.GrandTotal, now));
            }

            audit.Record(AuditActions.OrderCashCollected, nameof(Order), id, new { order.Number, order.GrandTotal });
            return db.SaveChangesAsync(ct);
        }, cancellationToken);

    /// <summary>Everything that matches, on any page and in any order.</summary>
    private IQueryable<OrderRow> Find(AdminOrdersQuery query)
    {
        var rows =
            from order in db.Orders
            join customer in db.Users on order.UserId equals customer.Id
            select new OrderRow { Order = order, Customer = customer };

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

        if (query.CustomerId is not null)
        {
            rows = rows.Where(row => row.Order.UserId == query.CustomerId);
        }

        if (query.Status is not null)
        {
            rows = rows.Where(row => row.Order.Status == query.Status);
        }

        if (query.PaymentMethod is not null)
        {
            rows = rows.Where(row => row.Order.PaymentMethod == query.PaymentMethod);
        }

        if (query.CashDue)
        {
            rows = rows.Where(row => row.Order.Status == OrderStatus.Delivered
                && row.Order.PaymentMethod == PaymentMethod.CashOnDelivery
                && row.Order.PaidAt == null);
        }

        if (query.RefundDue)
        {
            rows = rows.Where(row => db.Payments.Any(payment => payment.OrderId == row.Order.Id
                && payment.Status == PaymentStatus.Paid
                && ((payment.RefundDueAt != null && payment.RefundedAmount < payment.Amount)
                    || (row.Order.Status == OrderStatus.Returned && payment.RefundedAmount == 0))));
        }

        if (query.FromDate is not null)
        {
            rows = rows.Where(row => row.Order.CreatedAt >= query.FromDate);
        }

        if (query.ToDate is not null)
        {
            rows = rows.Where(row => row.Order.CreatedAt < query.ToDate);
        }

        return rows;
    }

    private async Task<IReadOnlyList<AdminPaymentResponse>> GetPaymentsAsync(
        Guid orderId, CancellationToken cancellationToken)
    {
        var payments = await db.Payments.AsNoTracking()
            .Where(payment => payment.OrderId == orderId)
            .OrderBy(payment => payment.CreatedAt)
            .ToListAsync(cancellationToken);
        var ids = payments.Select(payment => payment.Id).ToList();
        var given = (await refunds.Read(db.Refunds.Where(refund => ids.Contains(refund.PaymentId)))
            .ToListAsync(cancellationToken)).ToLookup(row => row.PaymentId, row => row.Refund);
        return
        [
            .. payments.Select(payment => new AdminPaymentResponse(
                payment.Id,
                payment.Provider,
                payment.Status,
                payment.Amount,
                payment.Refundable,
                payment.RefundDueAt is not null && payment.Refundable > 0,
                payment.PaidAt,
                [.. given[payment.Id]]))
        ];
    }

    /// <summary>Changes the order that the employee saw, or nothing.</summary>
    private async Task<AdminOrderResponse> ChangeAsync(
        Guid id, byte[] version, Func<Order, CancellationToken, Task> change, CancellationToken cancellationToken)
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

    private sealed class OrderRow
    {
        public required Order Order { get; init; }
        public required ApplicationUser Customer { get; init; }
    }
}
