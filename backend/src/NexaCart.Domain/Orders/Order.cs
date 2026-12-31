using NexaCart.Domain.Common;

namespace NexaCart.Domain.Orders;

/// <summary>What a customer bought. The amounts are those of the moment it was placed, whatever changes later.</summary>
public sealed class Order
{
    private readonly List<OrderStatusChange> _history = [];

    private Order()
    {
    }

    public int Id { get; private set; }
    public int UserId { get; private init; }
    public PaymentMethod PaymentMethod { get; private init; }
    public OrderStatus Status { get; private set; }

    public decimal Subtotal { get; private init; }
    public decimal ShippingFee { get; private init; }

    /// <summary>How much of the grand total is tax.</summary>
    public decimal TaxTotal { get; private init; }

    public decimal GrandTotal { get; private init; }

    /// <summary>Every status the order had, the oldest first.</summary>
    public IReadOnlyList<OrderStatusChange> History => _history;

    public static Order Place(int userId, PaymentMethod paymentMethod, OrderPrice price, DateTimeOffset now)
    {
        var order = new Order
        {
            UserId = userId,
            PaymentMethod = paymentMethod,
            Status = OrderStatus.Pending,
            Subtotal = price.Subtotal,
            ShippingFee = price.ShippingFee,
            TaxTotal = price.TaxTotal,
            GrandTotal = price.GrandTotal
        };
        order._history.Add(new OrderStatusChange
        {
            NewStatus = OrderStatus.Pending,
            ChangedByUserId = userId,
            CreatedAt = now
        });
        return order;
    }

    /// <summary>Moves the order on. The stock has to follow in the same transaction.</summary>
    /// <param name="status">The new status.</param>
    /// <param name="actor">Who asks for it. Not everybody can do everything.</param>
    /// <param name="userId">Null when the system does it.</param>
    /// <param name="note">For the history.</param>
    /// <param name="now">The current time.</param>
    /// <returns>What has to happen to the stock.</returns>
    public OrderStockEffect ChangeStatus(
        OrderStatus status, OrderActor actor, int? userId, string? note, DateTimeOffset now)
    {
        var effect = OrderLifecycle.Find(Status, status, PaymentMethod, actor)
            ?? throw new InvalidStateException(
                "order_status_not_allowed", $"The order is {Status} and can't become {status}");

        _history.Add(new OrderStatusChange
        {
            OldStatus = Status,
            NewStatus = status,
            ChangedByUserId = userId,
            Note = note,
            CreatedAt = now
        });
        Status = status;
        return effect;
    }
}
