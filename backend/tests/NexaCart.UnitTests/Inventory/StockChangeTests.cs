using NexaCart.Domain.Inventory;

namespace NexaCart.UnitTests.Inventory;

public class StockChangeTests
{
    [Theory]
    [InlineData(InventoryTransactionType.StockReceived, 3, 0)]
    [InlineData(InventoryTransactionType.StockAdjustmentIncrease, 3, 0)]
    [InlineData(InventoryTransactionType.StockAdjustmentDecrease, -3, 0)]
    [InlineData(InventoryTransactionType.OrderReservation, 0, 3)]
    [InlineData(InventoryTransactionType.ReservationRelease, 0, -3)]
    [InlineData(InventoryTransactionType.OrderDeduction, -3, -3)]
    [InlineData(InventoryTransactionType.ReturnRestock, 3, 0)]
    public void Type_decides_which_quantity_changes(InventoryTransactionType type, int onHand, int reserved) =>
        Assert.Equal(new StockChange(onHand, reserved), StockChange.Of(type, 3));

    [Fact]
    public void Every_type_is_known() => Assert.All(
        Enum.GetValues<InventoryTransactionType>(), type => Assert.NotEqual(default, StockChange.Of(type, 1)));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Quantity_is_always_positive(int quantity) => Assert.Throws<ArgumentOutOfRangeException>(
        () => StockChange.Of(InventoryTransactionType.StockReceived, quantity));
}
