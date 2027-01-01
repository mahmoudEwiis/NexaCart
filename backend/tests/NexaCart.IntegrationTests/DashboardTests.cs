using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Common;
using NexaCart.Application.Users;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

/// <summary>
/// What employees see first. The store has orders of other tests, so these compare before and after. A piece costs 100,
/// the delivery 60.
/// </summary>
[Collection(ApiTestGroup.Name)]
public sealed class DashboardTests(ApiFactory factory) : PaymentTestBase(factory)
{
    private const string Dashboard = "/api/v1/admin/dashboard";

    [Fact]
    public async Task Revenue_is_what_arrived_less_what_went_back()
    {
        var before = (await ReadAsync()).GetProperty("sales");
        var order = await StartAsync();
        // Not paid yet.
        await StartAsync();
        await SendAsync(Paid(order));
        await RefundAsync(order.PaymentId, 60);
        // The provider refuses this one, so nothing goes back.
        Gateway.RefusesRefunds = true;
        await RefundAsync(order.PaymentId, 10);

        var after = (await ReadAsync()).GetProperty("sales");

        Assert.Equal(160, Change(before, after, "paid"));
        Assert.Equal(60, Change(before, after, "refunded"));
        Assert.Equal(100, Change(before, after, "revenue"));
        Assert.Equal(0, Change(before, after, "previousRevenue"));
        Assert.Equal(2, Change(Day(before, 0), Day(after, 0), "orders"));
        Assert.Equal(100, Change(Day(before, 0), Day(after, 0), "revenue"));
        Assert.Equal(
            Number(after, "revenue"),
            after.GetProperty("days").EnumerateArray().Sum(day => Number(day, "revenue")));
    }

    [Fact]
    public async Task Money_belongs_to_the_day_in_Egypt()
    {
        var today = EgyptTime.DayOf(DateTimeOffset.UtcNow);
        var before = (await ReadAsync(days: 7)).GetProperty("sales");
        foreach (var paidAt in new[]
        {
            EgyptTime.StartOf(today),
            EgyptTime.StartOf(today).AddMinutes(-1),
            // The first moment that is shown, and the one before.
            EgyptTime.StartOf(today.AddDays(-6)),
            EgyptTime.StartOf(today.AddDays(-6)).AddMinutes(-1)
        })
        {
            var order = await StartAsync();
            await SendAsync(Paid(order));
            await WithDatabaseAsync(db => db.Payments
                .Where(payment => payment.Id == order.PaymentId)
                .ExecuteUpdateAsync(set => set.SetProperty(payment => payment.PaidAt, paidAt), Cancellation));
        }

        var dashboard = await ReadAsync(days: 7);
        var after = dashboard.GetProperty("sales");

        Assert.Equal($"{today:yyyy-MM-dd}", dashboard.GetProperty("to").GetString());
        Assert.Equal($"{today.AddDays(-6):yyyy-MM-dd}", dashboard.GetProperty("from").GetString());
        Assert.Equal(7, after.GetProperty("days").GetArrayLength());
        Assert.Equal(480, Change(before, after, "revenue"));
        Assert.Equal(160, Change(before, after, "previousRevenue"));
        foreach (var daysAgo in new[] { 0, 1, 6 })
        {
            Assert.Equal(160, Change(Day(before, daysAgo), Day(after, daysAgo), "paid"));
        }
    }

    [Fact]
    public async Task Orders_are_counted_by_what_became_of_them()
    {
        var customer = await NewCustomerAsync();
        var before = await ReadAsync();

        await OrderAsync(customer);
        await MoveAsync(await OrderAsync(customer), "Confirmed", "Processing", "Shipped", "Delivered");
        await MoveAsync(await OrderAsync(customer), "Cancelled");
        var last = await OrderAsync(customer);
        await MoveAsync(last, "Confirmed", "Processing", "Shipped", "Returned");
        await NewCustomerAsync();

        var after = await ReadAsync();
        var (old, now) = (before.GetProperty("orders"), after.GetProperty("orders"));
        Assert.Equal(4, Change(old, now, "placed"));
        foreach (var name in new[] { "completed", "cancelled", "returned", "pending" })
        {
            Assert.Equal(1, Change(old, now, name));
        }

        Assert.InRange(after.GetProperty("recentOrders").GetArrayLength(), 4, 5);
        Assert.Equal(last, Id(after.GetProperty("recentOrders")[0]));
        foreach (var name in new[] { "total", "new" })
        {
            Assert.Equal(1, Change(before.GetProperty("customers"), after.GetProperty("customers"), name));
        }
    }

    [Fact]
    public async Task Top_products_are_what_customers_kept()
    {
        var best = await AddPublishedAsync("S", "M");
        var second = await AddPublishedAsync("S");
        foreach (var variantId in best.VariantIds.Concat(second.VariantIds))
        {
            await ReceiveAsync(variantId, 5);
        }

        var customer = await NewCustomerAsync();
        // More than the other tests sell, and more than a cart can have.
        var kept = await BuyAsync(customer, best.VariantIds[0], 90);
        await BuyAsync(customer, best.VariantIds[1], 90);
        await BuyAsync(customer, second.VariantIds[0], 95);
        await BuyAsync(customer, second.VariantIds[0], 99, cancel: true);

        Assert.Equal([(best.Id, 180), (second.Id, 95)], (await ReadTopAsync()).Take(2));

        await WithDatabaseAsync(async db =>
        {
            var itemId = await db.Orders.Where(order => order.Id == kept)
                .SelectMany(order => order.Items).Select(item => item.Id).SingleAsync(Cancellation);
            var returned = Domain.Returns.ReturnRequest.Open(
                kept,
                Domain.Returns.ReturnReason.Damaged,
                null,
                [new Domain.Returns.ReturnItem { OrderItemId = itemId, Quantity = 88 }]);
            returned.Approve(null);
            db.ReturnRequests.Add(returned);
            await db.SaveChangesAsync(Cancellation);
            // Only what the store has back counts.
            Assert.Equal((best.Id, 180), (await ReadTopAsync())[0]);
            returned.Receive(new Dictionary<int, int>());
            await db.SaveChangesAsync(Cancellation);
        });

        Assert.Equal([(second.Id, 95), (best.Id, 92)], (await ReadTopAsync()).Take(2));
    }

    [Fact]
    public async Task Products_and_stock_are_those_for_sale_now()
    {
        var before = await ReadAsync();
        var product = await AddPublishedAsync("S", "M", "L");
        await ReceiveAsync(product.VariantIds[0], 3);
        await ReceiveAsync(product.VariantIds[1], 50);
        // A draft isn't for sale, but needs stock before it is.
        await AddProductAsync("S");

        var after = await ReadAsync();

        Assert.Equal(1, Change(before, after, "activeProducts"));
        Assert.Equal(1, Change(before.GetProperty("stock"), after.GetProperty("stock"), "low"));
        Assert.Equal(2, Change(before.GetProperty("stock"), after.GetProperty("stock"), "out"));
        var stock = after.GetProperty("stock");
        Assert.Equal(
            (await GetAsync($"{Inventory}/low-stock", Token)).Data.GetProperty("totalCount").GetInt32(),
            Number(stock, "low") + Number(stock, "out"));
    }

    [Theory]
    [InlineData(Roles.StoreManager, "sales orders recentOrders customers activeProducts stock topProducts")]
    [InlineData(Roles.OrderManager, "sales orders recentOrders customers")]
    [InlineData(Roles.ProductManager, "activeProducts topProducts")]
    [InlineData(Roles.InventoryManager, "activeProducts stock")]
    public async Task Employees_see_only_what_they_may(string role, string expected)
    {
        var token = (await SignInAsAsync(role)).AccessToken;

        var dashboard = await ReadAsync(token: token);

        Assert.Equal(
            expected.Split(' '),
            dashboard.EnumerateObject()
                .Where(part => part.Name is not ("from" or "to") && part.Value.ValueKind != JsonValueKind.Null)
                .Select(part => part.Name));
    }

    [Fact]
    public async Task Only_employees_and_known_periods_are_accepted()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await GetAsync($"{Dashboard}?days=8", Token)).Status);
        Assert.Equal(90, (await ReadAsync(days: 90)).GetProperty("sales").GetProperty("days").GetArrayLength());

        var customer = await SignInNewUserAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await GetAsync(Dashboard, customer.AccessToken)).Status);
    }

    private async Task<JsonElement> ReadAsync(int? days = null, string? token = null)
    {
        var read = await GetAsync(days is null ? Dashboard : $"{Dashboard}?days={days}", token ?? Token);
        Assert.Equal(HttpStatusCode.OK, read.Status);
        return read.Data;
    }

    private async Task<List<(Guid Id, int Quantity)>> ReadTopAsync() =>
    [
        .. (await ReadAsync()).GetProperty("topProducts").EnumerateArray()
            .Select(sold => (CatalogId(sold.GetProperty("product")), sold.GetProperty("quantity").GetInt32()))
    ];

    private async Task<int> OrderAsync(Customer customer)
    {
        await AddToCartAsync(customer, await AddForSaleAsync(stock: 5));
        var placed = await PlaceAsync(customer, 160);
        Assert.Equal(HttpStatusCode.Created, placed.Status);
        return Id(placed.Data);
    }

    /// <summary>Orders one piece, and then changes how many it was.</summary>
    private async Task<int> BuyAsync(Customer customer, Guid variantId, int quantity, bool cancel = false)
    {
        await AddToCartAsync(customer, variantId);
        var orderId = Id((await PlaceAsync(customer, 160)).Data);
        if (cancel)
        {
            await MoveAsync(orderId, "Cancelled");
        }

        await WithDatabaseAsync(db => db.Orders
            .Where(order => order.Id == orderId)
            .SelectMany(order => order.Items)
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.Quantity, quantity), Cancellation));
        return orderId;
    }

    private static JsonElement Day(JsonElement sales, int daysAgo)
    {
        var days = sales.GetProperty("days");
        return days[days.GetArrayLength() - 1 - daysAgo];
    }

    private static decimal Number(JsonElement part, string name) => part.GetProperty(name).GetDecimal();

    private static decimal Change(JsonElement before, JsonElement after, string name) =>
        Number(after, name) - Number(before, name);
}
