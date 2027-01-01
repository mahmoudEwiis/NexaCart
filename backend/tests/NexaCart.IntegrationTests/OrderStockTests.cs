using NexaCart.Application.Common.Exceptions;
using NexaCart.Application.Inventory;
using NexaCart.Domain.Common;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public sealed class OrderStockTests(ApiFactory factory) : InventoryTestBase(factory)
{
    [Fact]
    public async Task Twenty_orders_for_the_last_five_pieces_reserve_exactly_five()
    {
        var variantId = await AddVariantAsync(stock: 5);

        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => TryReserveAsync((variantId, 1))));

        Assert.Equal(5, results.Count(code => code is null));
        Assert.Equal(15, results.Count(code => code == "insufficient_stock"));
        await AssertStockAsync(variantId, onHand: 5, reserved: 5);
    }

    [Fact]
    public async Task Orders_and_an_employee_never_take_the_same_piece()
    {
        var variantId = await AddVariantAsync(stock: 5);

        var orders = Task.WhenAll(Enumerable.Range(0, 10).Select(_ => TryReserveAsync((variantId, 1))));
        var removals = Task.WhenAll(Enumerable.Range(0, 10).Select(_ =>
            AdjustAsync(variantId, "StockAdjustmentDecrease", 1, "Damaged")));

        var reserved = (await orders).Count(code => code is null);
        var removed = (await removals).Count(result => result.Status == System.Net.HttpStatusCode.OK);
        Assert.Equal(5, reserved + removed);
        await AssertStockAsync(variantId, onHand: 5 - removed, reserved);
    }

    [Fact]
    public async Task Orders_with_the_same_items_in_another_order_do_not_block_each_other()
    {
        var variants = (await AddProductAsync("S", "M", "L")).VariantIds;
        foreach (var variantId in variants)
        {
            await ReceiveAsync(variantId, 20);
        }

        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(index => TryReserveAsync(
            [.. (index % 2 == 0 ? variants : variants.Reverse()).Select(variantId => (variantId, 1))])));

        Assert.All(results, Assert.Null);
        foreach (var variantId in variants)
        {
            await AssertStockAsync(variantId, onHand: 20, reserved: 20);
        }
    }

    [Fact]
    public async Task All_items_are_reserved_or_none()
    {
        var product = await AddProductAsync("S", "M", "L");
        var (enough, few, none) = (product.VariantIds[0], product.VariantIds[1], product.VariantIds[2]);
        await ReceiveAsync(enough, 10);
        await ReceiveAsync(few, 1);

        // The same item twice counts as one.
        var error = await Assert.ThrowsAsync<ConflictException>(() =>
            ReserveAsync(NewOrderId(), (none, 1), (few, 1), (enough, 2), (few, 1)));

        Assert.Equal("insufficient_stock", error.Code);
        Assert.Equal($"Not enough in stock: {product.Name}-L, {product.Name}-M", error.Message);
        await AssertStockAsync(enough, onHand: 10, reserved: 0);
        await AssertStockAsync(few, onHand: 1, reserved: 0);
    }

    [Fact]
    public async Task Shipped_order_takes_its_stock_and_a_returned_one_brings_it_back()
    {
        var product = await AddProductAsync("S", "M");
        var (first, second) = (product.VariantIds[0], product.VariantIds[1]);
        await ReceiveAsync(first, 5);
        await ReceiveAsync(second, 5);
        var orderId = NewOrderId();

        await ReserveAsync(orderId, (first, 2), (second, 1));
        await AssertStockAsync(first, onHand: 5, reserved: 2);
        await MoveOrderAsync(stock => stock.DeductAsync(orderId, Cancellation));
        await AssertStockAsync(first, onHand: 3, reserved: 0);
        await AssertStockAsync(second, onHand: 4, reserved: 0);

        // Nothing is reserved any more, so there is nothing to release, and nothing to reserve again.
        await MoveOrderAsync(stock => stock.ReleaseAsync(orderId, Cancellation));
        await AssertStateAsync("stock_already_deducted", () => ReserveAsync(orderId, (first, 1)));
        await AssertStockAsync(first, onHand: 3, reserved: 0);

        await MoveOrderAsync(stock => stock.RestockAsync(orderId, Cancellation));
        await AssertStockAsync(first, onHand: 5, reserved: 0);
        await AssertStockAsync(second, onHand: 5, reserved: 0);
        var history = await TransactionsAsync($"orderId={orderId}&variantId={first}");
        Assert.Equal(
            ["ReturnRestock", "OrderDeduction", "OrderReservation"],
            history.Select(transaction => transaction.GetProperty("type").GetString()));
        Assert.All(history, transaction => Assert.Equal(orderId, transaction.GetProperty("orderId").GetInt32()));
    }

    [Fact]
    public async Task Cancelled_order_can_reserve_again_while_there_is_stock()
    {
        var variantId = await AddVariantAsync(stock: 3);
        var orderId = NewOrderId();

        await ReserveAsync(orderId, (variantId, 3));
        await MoveOrderAsync(stock => stock.ReleaseAsync(orderId, Cancellation));
        await AssertStockAsync(variantId, onHand: 3, reserved: 0);
        await ReserveAsync(orderId, (variantId, 3));
        await AssertStockAsync(variantId, onHand: 3, reserved: 3);

        await MoveOrderAsync(stock => stock.ReleaseAsync(orderId, Cancellation));
        await ReserveAsync(NewOrderId(), (variantId, 1));
        await Assert.ThrowsAsync<ConflictException>(() => ReserveAsync(orderId, (variantId, 3)));
        await AssertStockAsync(variantId, onHand: 3, reserved: 1);
    }

    [Fact]
    public async Task Repeating_a_step_at_the_same_moment_changes_the_stock_once()
    {
        var variantId = await AddVariantAsync(stock: 10);
        // Another order holds stock too, which a second release or deduction could take by mistake.
        await ReserveAsync(NewOrderId(), (variantId, 6));
        var (shipped, cancelled) = (NewOrderId(), NewOrderId());
        Task RepeatAsync(Func<IOrderStock, Task> action) =>
            Task.WhenAll(Enumerable.Range(0, 8).Select(_ => MoveOrderAsync(action)));

        await RepeatAsync(stock => stock.ReserveAsync(shipped, [new OrderStockItem(variantId, 2)], Cancellation));
        await RepeatAsync(stock => stock.ReserveAsync(cancelled, [new OrderStockItem(variantId, 1)], Cancellation));
        await AssertStockAsync(variantId, onHand: 10, reserved: 9);
        await RepeatAsync(stock => stock.ReleaseAsync(cancelled, Cancellation));
        await AssertStockAsync(variantId, onHand: 10, reserved: 8);
        await RepeatAsync(stock => stock.DeductAsync(shipped, Cancellation));
        await AssertStockAsync(variantId, onHand: 8, reserved: 6);
        await RepeatAsync(stock => stock.RestockAsync(shipped, Cancellation));
        await AssertStockAsync(variantId, onHand: 10, reserved: 6);
    }

    [Fact]
    public async Task Steps_out_of_order_are_refused()
    {
        var variantId = await AddVariantAsync(stock: 1);
        var orderId = NewOrderId();

        await MoveOrderAsync(stock => stock.ReleaseAsync(orderId, Cancellation));
        await AssertStateAsync(
            "stock_not_reserved", () => MoveOrderAsync(stock => stock.DeductAsync(orderId, Cancellation)));
        await ReserveAsync(orderId, (variantId, 1));
        await AssertStateAsync(
            "stock_not_deducted", () => MoveOrderAsync(stock => stock.RestockAsync(orderId, Cancellation)));
        await AssertStockAsync(variantId, onHand: 1, reserved: 1);
    }

    private async Task<string?> TryReserveAsync(params (Guid VariantId, int Quantity)[] items)
    {
        try
        {
            await ReserveAsync(NewOrderId(), items);
            return null;
        }
        catch (ConflictException exception)
        {
            return exception.Code;
        }
    }

    private static async Task AssertStateAsync(string code, Func<Task> action) =>
        Assert.Equal(code, (await Assert.ThrowsAsync<InvalidStateException>(action)).Code);
}
