using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Common;
using NexaCart.Application.Users;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

/// <summary>What employees see and change. <see cref="OrderStockTests"/> has what orders do.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class InventoryTests(ApiFactory factory) : InventoryTestBase(factory)
{
    [Fact]
    public async Task New_variant_starts_with_an_empty_stock()
    {
        var product = await AddProductAsync("S", "M");

        var stock = await ListAsync($"productId={product.Id}");

        Assert.Equal(product.VariantIds, stock.Select(VariantId));
        Assert.All(stock, item =>
        {
            AssertStock(item, onHand: 0, reserved: 0);
            Assert.Equal("OutOfStock", item.GetProperty("status").GetString());
            Assert.Equal(5, item.GetProperty("lowStockThreshold").GetInt32());
            Assert.Equal(product.Id, item.GetProperty("product").GetProperty("id").GetGuid());
        });
        Assert.Equal("M", stock[1].GetProperty("attributes")[0].GetProperty("value").GetString());
        Assert.Empty(await TransactionsAsync($"productId={product.Id}"));

        // One that is added later gets a stock too, and the others keep theirs.
        await ReceiveAsync(product.VariantIds[0], 4);
        var updated = await UpdateProductAsync(product, product.VariantIds[0], product.VariantIds[1], null);
        Assert.Equal(HttpStatusCode.OK, updated.Status);
        Assert.Equal([4, 0, 0], (await ListAsync($"productId={product.Id}")).Select(OnHand));
    }

    [Fact]
    public async Task Every_adjustment_leaves_a_transaction()
    {
        var variantId = await AddVariantAsync();

        var received = await AdjustAsync(variantId, "StockReceived", 10);
        Assert.Equal(HttpStatusCode.OK, received.Status);
        AssertStock(received.Data, onHand: 10, reserved: 0);
        Assert.Equal("InStock", received.Data.GetProperty("status").GetString());
        AssertStock((await AdjustAsync(variantId, "StockAdjustmentIncrease", 2, "Found two more")).Data, 12, 0);
        AssertStock((await AdjustAsync(variantId, "StockAdjustmentDecrease", 9, " Damaged ")).Data, 3, 0);

        var transactions = await TransactionsAsync($"variantId={variantId}");
        Assert.Equal(
            ["StockAdjustmentDecrease", "StockAdjustmentIncrease", "StockReceived"],
            transactions.Select(transaction => transaction.GetProperty("type").GetString()));
        var newest = transactions[0];
        Assert.Equal(9, newest.GetProperty("quantity").GetInt32());
        Assert.Equal(-9, newest.GetProperty("onHandChange").GetInt32());
        Assert.Equal(3, newest.GetProperty("onHandAfter").GetInt32());
        Assert.Equal("Damaged", newest.GetProperty("reason").GetString());
        Assert.Equal(UserId(Login), newest.GetProperty("userId").GetGuid());
        Assert.Equal("Sara Ali", newest.GetProperty("userName").GetString());
        Assert.Equal(JsonValueKind.Null, newest.GetProperty("orderId").ValueKind);

        Assert.Single(await TransactionsAsync($"variantId={variantId}&type=StockReceived"));
        Assert.Empty(await TransactionsAsync($"variantId={variantId}&toDate=2020-01-01T00:00:00Z"));
        Assert.Equal(3, (await TransactionsAsync($"variantId={variantId}&fromDate=2020-01-01T00:00:00Z")).Count);
    }

    [Fact]
    public async Task Activity_adds_up_every_day_of_a_product()
    {
        var product = await AddProductAsync("S", "M");
        var (small, medium) = (product.VariantIds[0], product.VariantIds[1]);
        await ReceiveAsync(small, 10);
        await ReceiveAsync(small, 5);
        await AdjustAsync(small, "StockAdjustmentDecrease", 2, "Damaged");
        await ReceiveAsync(medium, 4);
        var orderId = NewOrderId();
        await ReserveAsync(orderId, (small, 3));
        await MoveOrderAsync(stock => stock.DeductAsync(orderId, Cancellation));
        // Only the last 30 days count, and a day starts at midnight in Egypt, which is at 22:00 or 21:00 in UTC.
        var today = EgyptTime.DayOf(DateTimeOffset.UtcNow);
        await MoveToAsync(medium, EgyptTime.StartOf(today.AddDays(-29)));

        var activity = (await GetAsync($"{Inventory}/products/{product.Id}/activity", Token)).Data;

        Assert.Equal(Text(today.AddDays(-29)), activity.GetProperty("from").GetString());
        Assert.Equal(Text(today), activity.GetProperty("to").GetString());
        Assert.Equal(
            [(medium, Text(today.AddDays(-29)), 4, 0, 0), (small, Text(today), 15, 5, 3)],
            activity.GetProperty("changes").EnumerateArray().Select(day => (
                VariantId(day),
                day.GetProperty("day").GetString(),
                day.GetProperty("added").GetInt32(),
                day.GetProperty("removed").GetInt32(),
                day.GetProperty("shipped").GetInt32())));

        await MoveToAsync(medium, EgyptTime.StartOf(today.AddDays(-29)).AddSeconds(-1));
        var later = (await GetAsync($"{Inventory}/products/{product.Id}/activity", Token)).Data;
        Assert.Equal(small, VariantId(Assert.Single(later.GetProperty("changes").EnumerateArray())));

        async Task<IEnumerable<string?>> TypesAsync(string kind) =>
            (await TransactionsAsync($"productId={product.Id}&kind={kind}"))
                .Select(transaction => transaction.GetProperty("type").GetString());
        Assert.Equal(["StockReceived", "StockReceived", "StockReceived"], await TypesAsync("Added"));
        Assert.Equal(["OrderDeduction", "StockAdjustmentDecrease"], await TypesAsync("Removed"));
        Assert.Equal(["OrderReservation"], await TypesAsync("Reserved"));

        static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        Task MoveToAsync(Guid variantId, DateTimeOffset moment) => WithDatabaseAsync(db => db.InventoryTransactions
            .Where(transaction => transaction.ProductVariantId == variantId)
            .ExecuteUpdateAsync(
                set => set.SetProperty(transaction => transaction.CreatedAt, moment), Cancellation));
    }

    [Fact]
    public async Task Only_stock_that_is_there_and_not_reserved_can_be_removed()
    {
        var variantId = await AddVariantAsync(stock: 5);
        await ReserveAsync(NewOrderId(), (variantId, 2));

        var refused = await AdjustAsync(variantId, "StockAdjustmentDecrease", 4, "Lost");

        AssertError(refused, HttpStatusCode.Conflict, "insufficient_stock");
        await AssertStockAsync(variantId, onHand: 5, reserved: 2);
        AssertStock((await AdjustAsync(variantId, "StockAdjustmentDecrease", 3, "Lost")).Data, 2, 2);
        AssertError(
            await AdjustAsync(Guid.NewGuid(), "StockReceived", 1), HttpStatusCode.UnprocessableEntity, "variant_not_found");
    }

    [Fact]
    public async Task Invalid_adjustments_are_rejected_per_field()
    {
        var variantId = await AddVariantAsync();

        AssertField(await AdjustAsync(variantId, "StockReceived", 0), "quantity");
        AssertField(await AdjustAsync(variantId, "StockReceived", -5), "quantity");
        AssertField(await AdjustAsync(variantId, "StockReceived", 100_001), "quantity");
        AssertField(await AdjustAsync(variantId, "StockAdjustmentDecrease", 1), "reason");
        AssertField(await AdjustAsync(variantId, "StockAdjustmentIncrease", 1, " "), "reason");
        // Only orders do these.
        AssertField(await AdjustAsync(variantId, "OrderDeduction", 1, "Shipped"), "type");
        AssertField(await AdjustAsync(variantId, null, 1, "Forgot the type"), "type");
        Assert.Empty(await TransactionsAsync($"variantId={variantId}"));
    }

    [Fact]
    public async Task List_can_be_filtered_by_status_and_text()
    {
        var product = await AddProductAsync("S", "M", "L");
        var (few, many, reserved) = (product.VariantIds[0], product.VariantIds[1], product.VariantIds[2]);
        await ReceiveAsync(few, 5);
        await ReceiveAsync(many, 6);
        await ReceiveAsync(reserved, 3);
        await ReserveAsync(NewOrderId(), (reserved, 3));

        async Task<IEnumerable<Guid>> FindAsync(string query) => (await ListAsync(query)).Select(VariantId);
        Assert.Equal([few], await FindAsync($"productId={product.Id}&status=LowStock"));
        Assert.Equal([many], await FindAsync($"productId={product.Id}&status=InStock"));
        Assert.Equal([reserved], await FindAsync($"productId={product.Id}&status=OutOfStock"));
        Assert.Equal(product.VariantIds, await FindAsync($"search={product.Name.ToLowerInvariant()}"));
        Assert.Equal([many], await FindAsync($"search={product.Name}-M"));

        var changed = await SetThresholdAsync(many, 6);
        Assert.Equal("LowStock", changed.Data.GetProperty("status").GetString());
        Assert.Equal([few, many], await FindAsync($"productId={product.Id}&status=LowStock"));
        AssertField(await SetThresholdAsync(many, -1), "threshold");
        AssertField(await SetThresholdAsync(many, null), "threshold");
        AssertError(await SetThresholdAsync(Guid.NewGuid(), 1), HttpStatusCode.NotFound, "variant_not_found");
    }

    [Fact]
    public async Task Low_stock_shows_what_is_for_sale_and_running_out()
    {
        var product = await AddProductAsync("S", "M", "L");
        var archived = await AddProductAsync("S");
        await SendToAsync(HttpMethod.Patch, $"{Products}/{archived.Id}/status", Token, new { isActive = false });
        await ReceiveAsync(product.VariantIds[0], 2);
        await ReceiveAsync(product.VariantIds[2], 50);

        var low = new List<JsonElement>();
        for (var (page, pages) = (1, 1); page <= pages; page++)
        {
            var result = await GetAsync($"{Inventory}/low-stock?page={page}&pageSize=100", Token);
            low.AddRange(result.Data.GetProperty("items").EnumerateArray());
            pages = result.Data.GetProperty("totalPages").GetInt32();
        }

        // The tests share one database, so there are others.
        var ours = product.VariantIds.Concat(archived.VariantIds).ToHashSet();
        Assert.Equal([product.VariantIds[1], product.VariantIds[0]], low.Select(VariantId).Where(ours.Contains));
        var available = low.ConvertAll(item => item.GetProperty("available").GetInt32());
        Assert.Equal(available.Order(), available);
    }

    [Fact]
    public async Task Variant_with_a_history_can_not_be_deleted()
    {
        var product = await AddProductAsync("S", "M");
        var (used, unused) = (product.VariantIds[0], product.VariantIds[1]);
        await ReceiveAsync(used, 1);
        await AdjustAsync(used, "StockAdjustmentDecrease", 1, "Typed by mistake");

        var refused = await UpdateProductAsync(product, unused);
        AssertError(refused, HttpStatusCode.Conflict, "variant_has_history");
        Assert.Contains($"{product.Name}-S", Message(refused), StringComparison.Ordinal);
        AssertError(
            await SendToAsync(HttpMethod.Delete, $"{Products}/{product.Id}", Token),
            HttpStatusCode.Conflict,
            "variant_has_history");

        Assert.Equal(HttpStatusCode.OK, (await UpdateProductAsync(product, used)).Status);
        Assert.Equal([used], (await ListAsync($"productId={product.Id}")).Select(VariantId));

        var untouched = await AddProductAsync("S");
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await SendToAsync(HttpMethod.Delete, $"{Products}/{untouched.Id}", Token)).Status);
    }

    [Fact]
    public async Task Only_employees_of_the_inventory_can_see_and_change_it()
    {
        var variantId = await AddVariantAsync();
        var employee = (await SignInAsAsync(Roles.InventoryManager)).AccessToken;
        var others = (await SignInAsAsync(Roles.ProductManager, Roles.OrderManager)).AccessToken;
        var adjustment = new { variantId, type = "StockReceived", quantity = 1 };

        foreach (var path in new[] { Inventory, $"{Inventory}/low-stock", $"{Inventory}/transactions",
                     $"{Inventory}/products/{Guid.NewGuid()}/activity" })
        {
            Assert.Equal(HttpStatusCode.OK, (await GetAsync(path, employee)).Status);
            AssertError(await GetAsync(path, others), HttpStatusCode.Forbidden, "forbidden");
        }

        Assert.Equal(
            HttpStatusCode.OK,
            (await SendToAsync(HttpMethod.Post, $"{Inventory}/adjustments", employee, adjustment)).Status);
        AssertError(
            await SendToAsync(HttpMethod.Post, $"{Inventory}/adjustments", others, adjustment),
            HttpStatusCode.Forbidden,
            "forbidden");
        AssertError(
            await SendToAsync(HttpMethod.Put, $"{Inventory}/{variantId}/low-stock-threshold", others, new { threshold = 1 }),
            HttpStatusCode.Forbidden,
            "forbidden");
    }

    private Task<AuthResult> SetThresholdAsync(Guid variantId, int? threshold) => SendToAsync(
        HttpMethod.Put, $"{Inventory}/{variantId}/low-stock-threshold", Token, new { threshold });

    private static int OnHand(JsonElement item) => item.GetProperty("onHand").GetInt32();

    private static void AssertField(AuthResult result, string field)
    {
        AssertError(result, HttpStatusCode.BadRequest, "validation_failed");
        Assert.Equal(field, Assert.Single(result.Body.GetProperty("errors").EnumerateArray()
            .Select(error => error.GetProperty("field").GetString()).Distinct()));
    }
}
