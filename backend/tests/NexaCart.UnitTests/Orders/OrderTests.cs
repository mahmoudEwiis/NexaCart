using NexaCart.Domain.Common;
using NexaCart.Domain.Notifications;
using NexaCart.Domain.Orders;

namespace NexaCart.UnitTests.Orders;

public class OrderTests
{
    private static readonly Guid CustomerId = Guid.NewGuid();
    private static readonly Guid EmployeeId = Guid.NewGuid();

    private static readonly DateTimeOffset Start = new(2027, 1, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void New_order_waits_and_keeps_its_price()
    {
        var order = NewOrder(PaymentMethod.CashOnDelivery);

        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal((500, 60, 68.77m, 560), (order.Subtotal, order.ShippingFee, order.TaxTotal, order.GrandTotal));
        var step = Assert.Single(order.History);
        Assert.Null(step.OldStatus);
        Assert.Equal((OrderStatus.Pending, CustomerId, Start), (step.NewStatus, step.ChangedByUserId, step.CreatedAt));
    }

    [Fact]
    public void Every_step_until_the_delivery_is_recorded()
    {
        var order = NewOrder(PaymentMethod.CashOnDelivery);
        OrderStatus[] steps =
            [OrderStatus.Confirmed, OrderStatus.Processing, OrderStatus.Shipped, OrderStatus.Delivered];

        var effects = steps.Select((status, index) =>
            order.ChangeStatus(status, OrderActor.Employee, EmployeeId, $"Step {index}", Start.AddHours(index + 1))).ToList();

        // The stock leaves the store once.
        Assert.Equal(
            [OrderStockEffect.None, OrderStockEffect.None, OrderStockEffect.Deduct, OrderStockEffect.None], effects);
        Assert.Equal(OrderStatus.Delivered, order.Status);
        Assert.Equal([OrderStatus.Pending, .. steps], order.History.Select(step => step.NewStatus));
        Assert.Equal([null, OrderStatus.Pending, .. steps[..^1]], order.History.Select(step => step.OldStatus));
        var last = order.History[^1];
        Assert.Equal((EmployeeId, "Step 3", Start.AddHours(4)), (last.ChangedByUserId, last.Note, last.CreatedAt));
    }

    [Fact]
    public void Refused_change_leaves_the_order_alone()
    {
        var order = NewOrder(PaymentMethod.Online);

        var error = Assert.Throws<InvalidStateException>(
            () => order.ChangeStatus(OrderStatus.Confirmed, OrderActor.Employee, EmployeeId, null, Start));

        Assert.Equal("order_status_not_allowed", error.Code);
        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Single(order.History);
    }

    [Fact]
    public void Cancelling_twice_releases_the_stock_once()
    {
        var order = NewOrder(PaymentMethod.CashOnDelivery);

        Assert.Equal(
            OrderStockEffect.Release,
            order.ChangeStatus(OrderStatus.Cancelled, OrderActor.Customer, CustomerId, null, Start));
        Assert.Throws<InvalidStateException>(
            () => order.ChangeStatus(OrderStatus.Cancelled, OrderActor.Customer, CustomerId, null, Start));
    }

    [Fact]
    public void Shipment_is_known_from_the_shipping_until_the_delivery()
    {
        var order = NewOrder(PaymentMethod.CashOnDelivery);
        var shipment = new OrderShipment { CarrierName = "Fast", TrackingNumber = "F-1" };
        var corrected = new OrderShipment { CarrierName = "Fast", TrackingNumber = "F-2" };
        Move(order, OrderStatus.Confirmed, OrderStatus.Processing);
        Assert.Equal("order_not_on_its_way", Assert.Throws<InvalidStateException>(() => order.SetShipment(shipment)).Code);

        Move(order, OrderStatus.Shipped);
        order.SetShipment(shipment);
        order.SetShipment(corrected);
        Move(order, OrderStatus.Delivered);

        Assert.Throws<InvalidStateException>(() => order.SetShipment(shipment));
        Assert.Same(corrected, order.Shipment);
    }

    [Fact]
    public void Cash_is_collected_once_and_after_the_delivery()
    {
        var order = NewOrder(PaymentMethod.CashOnDelivery);
        Move(order, OrderStatus.Confirmed, OrderStatus.Processing, OrderStatus.Shipped);
        Assert.Equal("payment_not_due", Assert.Throws<InvalidStateException>(() => order.CollectPayment(Start)).Code);
        Assert.Null(order.PaidAt);

        Move(order, OrderStatus.Delivered);
        order.CollectPayment(Start.AddDays(2));

        Assert.Throws<InvalidStateException>(() => order.CollectPayment(Start.AddDays(3)));
        Assert.Equal(Start.AddDays(2), order.PaidAt);
    }

    [Fact]
    public void Customer_can_cancel_until_the_store_prepares_it()
    {
        var order = NewOrder(PaymentMethod.CashOnDelivery);
        Assert.True(order.CanBeCancelledByCustomer);
        Move(order, OrderStatus.Confirmed);
        Assert.True(order.CanBeCancelledByCustomer);
        Move(order, OrderStatus.Processing);
        Assert.False(order.CanBeCancelledByCustomer);
    }

    [Fact]
    public void Online_payment_confirms_the_order_without_a_user()
    {
        var order = NewOrder(PaymentMethod.Online);

        order.ChangeStatus(OrderStatus.Confirmed, OrderActor.System, userId: null, note: null, Start);

        Assert.Equal(OrderStatus.Confirmed, order.Status);
        Assert.Null(order.History[^1].ChangedByUserId);
    }

    [Fact]
    public void Price_has_to_be_the_price_of_the_items() => Assert.Throws<ArgumentOutOfRangeException>(
        () => Order.Place(Details(PaymentMethod.CashOnDelivery), OrderPrice.Calculate([new(250, 1)], 60, null, 14), Start));

    [Fact]
    public void Discount_has_to_be_the_discount_of_the_items() => Assert.Throws<ArgumentOutOfRangeException>(
        () => Order.Place(
            Details(PaymentMethod.CashOnDelivery), OrderPrice.Calculate([new(250, 2)], 60, null, 14, discount: 10), Start));

    [Fact]
    public void Only_an_online_order_waits_for_its_payment()
    {
        var online = NewOrder(PaymentMethod.Online);
        Assert.True(online.IsWaitingForPayment);
        Assert.Equal(Start.AddMinutes(30), online.ReservationExpiresAt);

        online.ChangeStatus(OrderStatus.Confirmed, OrderActor.System, userId: null, note: null, Start);
        Assert.False(online.IsWaitingForPayment);
        Assert.False(NewOrder(PaymentMethod.CashOnDelivery).IsWaitingForPayment);
    }

    [Fact]
    public void Late_payment_confirms_an_order_that_only_ran_out_of_time()
    {
        var late = NewOrder(PaymentMethod.Online);
        late.ChangeStatus(OrderStatus.Cancelled, OrderActor.System, userId: null, note: null, Start.AddHours(1));
        Assert.Equal(OrderStockEffect.Reserve, late.ConfirmPayment(Start.AddHours(2)));
        Assert.Equal((OrderStatus.Confirmed, Start.AddHours(2)), (late.Status, late.PaidAt));
        Assert.False(late.CanBePaidOnline);

        var unwanted = NewOrder(PaymentMethod.Online);
        unwanted.ChangeStatus(OrderStatus.Cancelled, OrderActor.Customer, CustomerId, note: null, Start);
        Assert.Throws<InvalidStateException>(() => unwanted.ConfirmPayment(Start));
        Assert.Null(unwanted.PaidAt);
        Assert.False(NewOrder(PaymentMethod.CashOnDelivery).CanBePaidOnline);
    }

    [Theory]
    [InlineData(PaymentMethod.Online, false)]
    [InlineData(PaymentMethod.CashOnDelivery, true)]
    public void Time_limit_belongs_to_online_payments(PaymentMethod paymentMethod, bool hasLimit)
    {
        var details = Details(paymentMethod) with { ReservationExpiresAt = hasLimit ? Start.AddMinutes(30) : null };

        Assert.Throws<ArgumentException>(
            () => Order.Place(details, OrderPrice.Calculate([new(250, 2)], 60, null, 14), Start));
    }

    [Theory]
    [InlineData(1, 30)]
    [InlineData(2, 60)]
    [InlineData(3, 90)]
    public void Returned_pieces_are_worth_what_was_paid_for_them(int quantity, int paid)
    {
        var item = new OrderItem
        {
            ProductVariantId = Guid.NewGuid(),
            Sku = "SHIRT-S",
            ProductName = "Shirt",
            UnitPrice = 40,
            Quantity = 3,
            DiscountAmount = 30
        };

        Assert.Equal(paid, item.PaidFor(quantity));
    }

    [Fact]
    public void Customer_is_told_about_the_last_step()
    {
        var order = NewOrder(PaymentMethod.CashOnDelivery);
        Assert.Throws<ArgumentException>(() => Notification.About(order, Start));

        Move(order, OrderStatus.Confirmed, OrderStatus.Processing);
        var notification = Notification.About(order, Start);
        Assert.Equal((CustomerId, NotificationType.OrderProcessing), (notification.UserId, notification.Type));
        Assert.Equal((Start, null), (notification.EmailDueAt, notification.ReadAt));

        Move(order, OrderStatus.Cancelled);
        Assert.Equal(NotificationType.OrderCancelled, Notification.About(order, Start).Type);

        var unpaid = NewOrder(PaymentMethod.Online);
        unpaid.ChangeStatus(OrderStatus.Cancelled, OrderActor.System, userId: null, note: null, Start);
        Assert.Equal(NotificationType.OrderNotPaid, Notification.About(unpaid, Start).Type);
    }

    private static void Move(Order order, params OrderStatus[] statuses)
    {
        foreach (var status in statuses)
        {
            order.ChangeStatus(status, OrderActor.Employee, EmployeeId, note: null, Start);
        }
    }

    private static Order NewOrder(PaymentMethod paymentMethod) =>
        Order.Place(Details(paymentMethod), OrderPrice.Calculate([new(250, 2)], 60, null, 14), Start);

    private static OrderDetails Details(PaymentMethod paymentMethod) => new(
        "270101-123456",
        Guid.NewGuid(),
        CustomerId,
        paymentMethod,
        new OrderAddress
        {
            RecipientName = "Sara Ali",
            PhoneNumber = "01012345678",
            GovernorateName = "Cairo",
            GovernorateNameAr = "القاهرة",
            City = "Nasr City",
            Street = "Makram Ebeid",
            BuildingNumber = "1"
        },
        [new OrderItem { ProductVariantId = Guid.NewGuid(), Sku = "SHIRT-S", ProductName = "Shirt", UnitPrice = 250, Quantity = 2 }],
        ReservationExpiresAt: paymentMethod == PaymentMethod.Online ? Start.AddMinutes(30) : null);
}
