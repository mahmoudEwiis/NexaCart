using NexaCart.Domain.Common;

namespace NexaCart.Domain.Orders;

/// <summary>What a customer chose at the checkout.</summary>
/// <param name="Number">What people call the order. No two orders share one.</param>
/// <param name="IdempotencyKey">Made by the client for one checkout, so that sending it again makes no second order.</param>
/// <param name="UserId">The customer.</param>
/// <param name="PaymentMethod">How it will be paid.</param>
/// <param name="Address">Where it goes.</param>
/// <param name="Items">At least one.</param>
/// <param name="CouponCode">Null without a coupon.</param>
/// <param name="ReservationExpiresAt">How long the stock waits for an online payment. Null for cash.</param>
public sealed record OrderDetails(
    string Number,
    Guid IdempotencyKey,
    Guid UserId,
    PaymentMethod PaymentMethod,
    OrderAddress Address,
    IReadOnlyCollection<OrderItem> Items,
    string? CouponCode = null,
    DateTimeOffset? ReservationExpiresAt = null);

/// <summary>What a customer bought. The amounts are those of the moment it was placed, whatever changes later.</summary>
public sealed class Order : IAuditable
{
    private readonly List<OrderItem> _items = [];
    private readonly List<OrderStatusChange> _history = [];

    private Order()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>What customers and employees call the order. It doesn't tell how many orders there are.</summary>
    public string Number { get; private init; } = null!;

    /// <summary>The same for every attempt to place this order, and different for any other order of the customer.</summary>
    public Guid IdempotencyKey { get; private init; }

    public Guid UserId { get; private init; }
    public PaymentMethod PaymentMethod { get; private init; }
    public OrderStatus Status { get; private set; }

    public decimal Subtotal { get; private init; }

    /// <summary>What the coupon took off the products.</summary>
    public decimal DiscountTotal { get; private init; }

    public decimal ShippingFee { get; private init; }

    /// <summary>How much of the grand total is tax.</summary>
    public decimal TaxTotal { get; private init; }

    public decimal GrandTotal { get; private init; }

    /// <summary>What it was called when the order was placed. Null without a coupon.</summary>
    public string? CouponCode { get; private init; }

    /// <summary>
    /// When an order that is paid online stops waiting for its payment. Null for cash, which waits until the delivery.
    /// </summary>
    public DateTimeOffset? ReservationExpiresAt { get; private init; }

    /// <summary>When the store got the money. Cash can come days after the delivery, with the carrier.</summary>
    public DateTimeOffset? PaidAt { get; private set; }

    /// <summary>Null until the order is shipped.</summary>
    public OrderShipment? Shipment { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }

    /// <summary>Changes with every save, so two employees can't change the order at the same moment.</summary>
    public byte[] RowVersion { get; private set; } = [];

    public OrderAddress Address { get; private init; } = null!;

    /// <summary>In any order when they come from the database. Their position says which one is first.</summary>
    public IReadOnlyList<OrderItem> Items => _items;

    /// <summary>Every status the order had, the oldest first.</summary>
    public IReadOnlyList<OrderStatusChange> History => _history;

    /// <summary>Whether the customer paid the carrier, and the store still waits for the cash.</summary>
    public bool CanCollectPayment =>
        PaymentMethod == PaymentMethod.CashOnDelivery && Status == OrderStatus.Delivered && PaidAt is null;

    /// <summary>Whether it has to be paid online before the store does anything.</summary>
    public bool IsWaitingForPayment => PaymentMethod == PaymentMethod.Online && Status == OrderStatus.Pending;

    /// <summary>
    /// Whether an online payment that arrives now confirms it. That is also possible after the time was over, but not
    /// when somebody cancelled it on purpose. Needs the history.
    /// </summary>
    public bool CanBePaidOnline => IsWaitingForPayment
        || (PaymentMethod == PaymentMethod.Online
            && PaidAt is null
            && _history[^1] is { NewStatus: OrderStatus.Cancelled, ChangedByUserId: null });

    /// <summary>When the customer got it. Null before, and when it came back. Needs the history.</summary>
    public DateTimeOffset? DeliveredAt => Status == OrderStatus.Delivered
        ? _history.Single(step => step.NewStatus == OrderStatus.Delivered).CreatedAt
        : null;

    /// <summary>Whether the customer can still change their mind.</summary>
    public bool CanBeCancelledByCustomer =>
        OrderLifecycle.Find(Status, OrderStatus.Cancelled, PaymentMethod, OrderActor.Customer) is not null;

    public static Order Place(OrderDetails details, OrderPrice price, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(
            details.Items.Sum(item => item.LineTotal), price.Subtotal, nameof(price));
        ArgumentOutOfRangeException.ThrowIfNotEqual(
            details.Items.Sum(item => item.DiscountAmount), price.DiscountTotal, nameof(price));

        if (details.ReservationExpiresAt is null == (details.PaymentMethod == PaymentMethod.Online))
        {
            throw new ArgumentException("Only an online payment has a time limit, and it needs one.", nameof(details));
        }

        var order = new Order
        {
            Number = details.Number,
            IdempotencyKey = details.IdempotencyKey,
            UserId = details.UserId,
            PaymentMethod = details.PaymentMethod,
            Address = details.Address,
            Status = OrderStatus.Pending,
            CouponCode = details.CouponCode,
            ReservationExpiresAt = details.ReservationExpiresAt,
            Subtotal = price.Subtotal,
            DiscountTotal = price.DiscountTotal,
            ShippingFee = price.ShippingFee,
            TaxTotal = price.TaxTotal,
            GrandTotal = price.GrandTotal
        };
        foreach (var item in details.Items)
        {
            item.Position = order._items.Count + 1;
            order._items.Add(item);
        }

        order._history.Add(new OrderStatusChange
        {
            NewStatus = OrderStatus.Pending,
            ChangedByUserId = details.UserId,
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
        OrderStatus status, OrderActor actor, Guid? userId, string? note, DateTimeOffset now)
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

    /// <summary>Records that the online payment arrived. The stock has to follow in the same transaction.</summary>
    /// <returns>What has to happen to the stock.</returns>
    public OrderStockEffect ConfirmPayment(DateTimeOffset now)
    {
        if (!CanBePaidOnline)
        {
            throw new InvalidStateException("order_not_payable", $"The order is {Status} and can't be paid");
        }

        PaidAt = now;
        return ChangeStatus(OrderStatus.Confirmed, OrderActor.System, userId: null, note: null, now);
    }

    /// <summary>Says who brings the order. Can be corrected until it arrives.</summary>
    public void SetShipment(OrderShipment shipment)
    {
        if (Status != OrderStatus.Shipped)
        {
            throw new InvalidStateException("order_not_on_its_way", $"The order is {Status}, not on its way");
        }

        Shipment = shipment;
    }

    /// <summary>Records that the store has the cash.</summary>
    public void CollectPayment(DateTimeOffset now)
    {
        if (!CanCollectPayment)
        {
            throw new InvalidStateException("payment_not_due", "There is no cash to collect for this order");
        }

        PaidAt = now;
    }
}
