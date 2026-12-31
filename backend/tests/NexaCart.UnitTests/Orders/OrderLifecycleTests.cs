using NexaCart.Domain.Orders;
using static NexaCart.Domain.Orders.OrderActor;
using static NexaCart.Domain.Orders.OrderStatus;
using static NexaCart.Domain.Orders.PaymentMethod;

namespace NexaCart.UnitTests.Orders;

public class OrderLifecycleTests
{
    /// <summary>Everything that is allowed, for one or both ways to pay.</summary>
    private static readonly (OrderStatus From, OrderStatus To, OrderActor Actor, PaymentMethod[] Methods, OrderStockEffect Effect)[]
        Allowed =
        [
            (Pending, Confirmed, Employee, [CashOnDelivery], OrderStockEffect.None),
            (Pending, Confirmed, OrderActor.System, [Online], OrderStockEffect.None),
            (Pending, Cancelled, OrderActor.System, [Online], OrderStockEffect.Release),
            (Cancelled, Confirmed, OrderActor.System, [Online], OrderStockEffect.Reserve),
            (Pending, Cancelled, Customer, [CashOnDelivery, Online], OrderStockEffect.Release),
            (Pending, Cancelled, Employee, [CashOnDelivery, Online], OrderStockEffect.Release),
            (Confirmed, Cancelled, Customer, [CashOnDelivery, Online], OrderStockEffect.Release),
            (Confirmed, Cancelled, Employee, [CashOnDelivery, Online], OrderStockEffect.Release),
            (Confirmed, Processing, Employee, [CashOnDelivery, Online], OrderStockEffect.None),
            (Processing, Cancelled, Employee, [CashOnDelivery, Online], OrderStockEffect.Release),
            (Processing, Shipped, Employee, [CashOnDelivery, Online], OrderStockEffect.Deduct),
            (Shipped, Delivered, Employee, [CashOnDelivery, Online], OrderStockEffect.None),
            (Shipped, Returned, Employee, [CashOnDelivery, Online], OrderStockEffect.Restock)
        ];

    [Fact]
    public void Only_the_listed_changes_are_allowed()
    {
        var expected = Allowed.SelectMany(
            rule => rule.Methods, (rule, method) => (rule.From, rule.To, rule.Actor, method, rule.Effect));

        var actual =
            from start in Enum.GetValues<OrderStatus>()
            from end in Enum.GetValues<OrderStatus>()
            from actor in Enum.GetValues<OrderActor>()
            from method in Enum.GetValues<PaymentMethod>()
            let effect = OrderLifecycle.Find(start, end, method, actor)
            where effect is not null
            select (start, end, actor, method, effect.Value);

        Assert.Equal(expected.Order(), actual.Order());
    }

    [Theory]
    [InlineData(Delivered)]
    [InlineData(Cancelled)]
    [InlineData(Returned)]
    public void Finished_orders_stay_as_they_are(OrderStatus status) => Assert.All(
        Enum.GetValues<OrderActor>(),
        actor => Assert.Empty(OrderLifecycle.NextFor(status, CashOnDelivery, actor)));

    [Fact]
    public void Next_statuses_depend_on_who_asks()
    {
        Assert.Equal([Processing, Cancelled], OrderLifecycle.NextFor(Confirmed, CashOnDelivery, Employee));
        Assert.Equal([Cancelled], OrderLifecycle.NextFor(Confirmed, CashOnDelivery, Customer));
        Assert.Empty(OrderLifecycle.NextFor(Processing, CashOnDelivery, Customer));
    }
}
