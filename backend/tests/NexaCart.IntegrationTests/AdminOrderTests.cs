using System.Net;
using System.Text.Json;
using NexaCart.Application.Users;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public sealed class AdminOrderTests(ApiFactory factory) : OrderTestBase(factory)
{
    private const string AdminOrders = "/api/v1/admin/orders";

    private static readonly object Shipment = new { carrierName = " Fast ", trackingNumber = "F-1" };

    [Fact]
    public async Task Cash_order_goes_from_the_cart_to_the_collected_cash()
    {
        var variantId = await AddForSaleAsync(stock: 5);
        var (customer, id) = await PlaceNewAsync(variantId, 2);
        var order = await ReadAsync(id);
        Assert.Equal(["Confirmed", "Cancelled"], Next(order));
        await AssertRowAsync(order, "ToConfirm");

        order = await MoveAsync(id, "Confirmed");
        await AssertRowAsync(order, "ToPrepare");
        order = await MoveAsync(id, "Processing", note: " Gift wrap ");
        await AssertRowAsync(order, "ToShip");
        await AssertStockAsync(variantId, onHand: 5, reserved: 2);
        order = await MoveAsync(id, "Shipped", shipment: Shipment);
        await AssertStockAsync(variantId, onHand: 3, reserved: 0);
        Assert.Equal(["Delivered", "Returned"], Next(order));
        await AssertRowAsync(order, "OnTheWay");
        AssertError(await CollectAsync(id, order), HttpStatusCode.Conflict, "payment_not_due");

        order = await MoveAsync(id, "Delivered");
        Assert.Empty(Next(order));
        Assert.True(order.GetProperty("canCollectPayment").GetBoolean());
        Assert.Equal(JsonValueKind.Null, order.GetProperty("paidAt").ValueKind);
        Assert.Equal([id], await FindAsync($"cashDue=true&search={Number(order)}"));
        await AssertRowAsync(order, "CashDue");

        var collected = await CollectAsync(id, order);
        Assert.Equal(HttpStatusCode.OK, collected.Status);
        Assert.False(collected.Data.GetProperty("canCollectPayment").GetBoolean());
        Assert.NotEqual(JsonValueKind.Null, collected.Data.GetProperty("paidAt").ValueKind);
        Assert.Empty(await FindAsync($"cashDue=true&search={Number(order)}"));
        await AssertRowAsync(collected.Data, waitsFor: null);
        AssertError(await CollectAsync(id, collected.Data), HttpStatusCode.Conflict, "payment_not_due");
        await AssertStockAsync(variantId, onHand: 3, reserved: 0);

        var steps = order.GetProperty("steps").EnumerateArray().ToList();
        Assert.Equal(
            ["Pending", "Confirmed", "Processing", "Shipped", "Delivered"],
            steps.Select(step => step.GetProperty("status").GetString()));
        Assert.Equal("Gift wrap", steps[2].GetProperty("note").GetString());
        Assert.All(steps, step => Assert.False(string.IsNullOrEmpty(step.GetProperty("userName").GetString())));

        // The customer can follow it, but doesn't read the notes.
        var seen = (await GetAsync($"{Orders}/{id}", customer.Token)).Data;
        Assert.Equal("Delivered", seen.GetProperty("status").GetString());
        Assert.Equal("Fast", seen.GetProperty("shipment").GetProperty("carrierName").GetString());
        Assert.Equal("F-1", seen.GetProperty("shipment").GetProperty("trackingNumber").GetString());
        Assert.DoesNotContain("Gift wrap", seen.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cancelled_and_returned_orders_give_the_stock_back()
    {
        var variantId = await AddForSaleAsync(stock: 5);
        var (_, cancelled) = await PlaceNewAsync(variantId, 2);
        var (_, returned) = await PlaceNewAsync(variantId);
        await MoveAsync(cancelled, "Confirmed");
        await MoveAsync(cancelled, "Processing");
        await MoveAsync(returned, "Confirmed");
        await MoveAsync(returned, "Processing");
        await MoveAsync(returned, "Shipped", shipment: Shipment);
        await AssertStockAsync(variantId, onHand: 4, reserved: 2);

        var order = await MoveAsync(cancelled, "Cancelled", "Out of reach");
        await AssertStockAsync(variantId, onHand: 4, reserved: 0);
        Assert.Empty(Next(order));
        order = await MoveAsync(returned, "Returned", "Refused");
        await AssertStockAsync(variantId, onHand: 5, reserved: 0);
        Assert.False(order.GetProperty("canCollectPayment").GetBoolean());
    }

    [Fact]
    public async Task Steps_that_are_not_allowed_change_nothing()
    {
        var variantId = await AddForSaleAsync(stock: 5);
        var (_, id) = await PlaceNewAsync(variantId);
        var order = await ReadAsync(id);

        foreach (var status in new[] { "Pending", "Processing", "Delivered" })
        {
            AssertError(await ChangeAsync(id, order, status), HttpStatusCode.Conflict, "order_status_not_allowed");
        }

        AssertError(
            await ChangeAsync(id, order, "Shipped", shipment: Shipment),
            HttpStatusCode.Conflict,
            "order_status_not_allowed");
        AssertError(await SetShipmentAsync(id, order, Shipment), HttpStatusCode.Conflict, "order_not_on_its_way");
        await AssertStockAsync(variantId, onHand: 5, reserved: 1);
        Assert.Equal(order.GetRawText(), (await ReadAsync(id)).GetRawText());
    }

    [Fact]
    public async Task Employees_at_the_same_moment_change_an_order_once()
    {
        var variantId = await AddForSaleAsync(stock: 10);
        var (_, id) = await PlaceNewAsync(variantId, 2);
        await MoveAsync(id, "Confirmed");
        var order = await MoveAsync(id, "Processing");

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(index => index % 2 == 0
            ? ChangeAsync(id, order, "Shipped", shipment: Shipment)
            : ChangeAsync(id, order, "Cancelled", "Changed their mind")));

        var winner = Assert.Single(results, result => result.Status == HttpStatusCode.OK);
        Assert.All(results.Where(result => result != winner), result =>
            AssertError(result, HttpStatusCode.Conflict, "order_changed"));
        var shipped = winner.Data.GetProperty("order").GetProperty("status").GetString() == "Shipped";
        await AssertStockAsync(variantId, onHand: shipped ? 8 : 10, reserved: 0);
        Assert.Equal(4, (await ReadAsync(id)).GetProperty("steps").GetArrayLength());
    }

    [Fact]
    public async Task Employee_decides_about_the_order_they_saw()
    {
        var variantId = await AddForSaleAsync(stock: 5);
        var (_, id) = await PlaceNewAsync(variantId);
        var old = await ReadAsync(id);
        await MoveAsync(id, "Confirmed");

        AssertError(await ChangeAsync(id, old, "Cancelled", "Too late"), HttpStatusCode.Conflict, "order_changed");

        await MoveAsync(id, "Processing");
        var shipped = await MoveAsync(id, "Shipped", shipment: Shipment);
        var corrected = await SetShipmentAsync(id, shipped, new { carrierName = "Ali" });
        Assert.Equal(HttpStatusCode.OK, corrected.Status);
        var shipment = corrected.Data.GetProperty("order").GetProperty("shipment");
        Assert.Equal("Ali", shipment.GetProperty("carrierName").GetString());
        Assert.Equal(JsonValueKind.Null, shipment.GetProperty("trackingNumber").ValueKind);
        // The correction counts as a change too.
        AssertError(await SetShipmentAsync(id, shipped, Shipment), HttpStatusCode.Conflict, "order_changed");
    }

    [Fact]
    public async Task Request_has_to_say_why_and_who_brings_it()
    {
        var (_, id) = await PlaceNewAsync(await AddForSaleAsync(stock: 5));
        var order = await ReadAsync(id);

        foreach (var result in new[]
        {
            await ChangeAsync(id, order, "Cancelled"),
            await ChangeAsync(id, order, "Cancelled", " "),
            await ChangeAsync(id, order, "Shipped"),
            await ChangeAsync(id, order, "Shipped", shipment: new { carrierName = "" }),
            await ChangeAsync(id, order, "Lost"),
            await ChangeAsync(id, order, null),
            await ChangeAsync(id, order, "Confirmed", new string('a', 501)),
            await SendToAsync(HttpMethod.Patch, $"{AdminOrders}/{id}/status", Token, new { status = "Confirmed" }),
            await SetShipmentAsync(id, order, null),
            await SendToAsync(HttpMethod.Post, $"{AdminOrders}/{id}/cash-collection", Token, new { })
        })
        {
            Assert.Equal(HttpStatusCode.BadRequest, result.Status);
        }

        AssertError(await ChangeAsync(Guid.NewGuid(), order, "Confirmed"), HttpStatusCode.NotFound, "order_not_found");
        AssertError(await GetAsync($"{AdminOrders}/{Guid.NewGuid()}", Token), HttpStatusCode.NotFound, "order_not_found");
    }

    [Fact]
    public async Task Orders_are_found_by_what_employees_know()
    {
        var variantId = await AddForSaleAsync(stock: 10);
        var (_, first) = await PlaceNewAsync(variantId, 2);
        var (_, second) = await PlaceNewAsync(variantId);
        var order = await MoveAsync(first, "Confirmed");
        var number = Number(order);
        var email = order.GetProperty("customer").GetProperty("email").GetString()!;

        Assert.Equal([first], await FindAsync($"search={number}"));
        Assert.Equal([first], await FindAsync($"search={Uri.EscapeDataString(email)}"));
        Assert.Equal([second, first], (await FindAsync("search=01012345678")).Where(id => id == first || id == second));
        Assert.Equal([first], await FindAsync($"search={number}&status=Confirmed"));
        Assert.Empty(await FindAsync($"search={number}&status=Pending"));
        Assert.Empty(await FindAsync($"search={number}&cashDue=true"));
        Assert.Equal([first], await FindAsync($"search={number}&paymentMethod=CashOnDelivery"));
        Assert.Empty(await FindAsync($"search={number}&paymentMethod=Online"));
        Assert.Equal(
            HttpStatusCode.BadRequest, (await GetAsync($"{AdminOrders}/counts?paymentMethod=Gold", Token)).Status);
        var counts = (await GetAsync($"{AdminOrders}/counts?search={number}&paymentMethod=Online", Token)).Data;
        Assert.Equal(0, counts.GetProperty("toPrepare").GetInt32());
        Assert.Empty(await FindAsync($"search={number}&toDate=2020-01-01T00:00:00Z"));
        Assert.Equal([first], await FindAsync($"search={number}&fromDate=2020-01-01T00:00:00Z"));
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await GetAsync($"{AdminOrders}?fromDate=2027-01-02T00:00:00Z&toDate=2027-01-01T00:00:00Z", Token)).Status);

        var row = (await GetAsync($"{AdminOrders}?search={number}", Token)).Data.GetProperty("items")[0];
        Assert.Equal(2, row.GetProperty("itemCount").GetInt32());
        Assert.Equal(260, row.GetProperty("grandTotal").GetDecimal());
        Assert.Equal("Cairo", row.GetProperty("governorateName").GetString());
        Assert.False(row.GetProperty("isPaid").GetBoolean());
    }

    [Fact]
    public async Task Only_employees_of_orders_get_in()
    {
        var (customer, id) = await PlaceNewAsync(await AddForSaleAsync(stock: 5));
        var order = await ReadAsync(id);
        var manager = (await SignInAsAsync(Roles.OrderManager)).AccessToken;
        var other = (await SignInAsAsync(Roles.ProductManager)).AccessToken;

        foreach (var token in new[] { customer.Token, other })
        {
            AssertError(await GetAsync($"{AdminOrders}/{id}", token), HttpStatusCode.Forbidden, "forbidden");
            AssertError(await GetAsync($"{AdminOrders}/counts", token), HttpStatusCode.Forbidden, "forbidden");
            AssertError(await ChangeAsync(id, order, "Confirmed", token: token), HttpStatusCode.Forbidden, "forbidden");
        }

        Assert.Equal(HttpStatusCode.OK, (await ChangeAsync(id, order, "Confirmed", token: manager)).Status);
    }

    private async Task<(Customer Customer, Guid OrderId)> PlaceNewAsync(Guid variantId, int quantity = 1)
    {
        var customer = await NewCustomerAsync();
        await AddToCartAsync(customer, variantId, quantity);
        var placed = await PlaceAsync(customer, (quantity * 100) + 60);
        Assert.Equal(HttpStatusCode.Created, placed.Status);
        return (customer, Id(placed.Data));
    }

    private async Task<JsonElement> ReadAsync(Guid id) => (await GetAsync($"{AdminOrders}/{id}", Token)).Data;

    private async Task<List<Guid>> FindAsync(string query)
    {
        var result = await GetAsync($"{AdminOrders}?pageSize=100&{query}", Token);
        Assert.Equal(HttpStatusCode.OK, result.Status);
        return [.. result.Data.GetProperty("items").EnumerateArray().Select(Id)];
    }

    /// <summary>The row knows enough to move the order on, and the order is counted where it waits.</summary>
    private async Task AssertRowAsync(JsonElement order, string? waitsFor)
    {
        var row = Assert.Single(
            (await GetAsync($"{AdminOrders}?search={Number(order)}", Token)).Data.GetProperty("items").EnumerateArray());
        Assert.Equal(Version(order), Version(row));
        Assert.Equal(Next(order), Next(row));
        Assert.Equal(
            order.GetProperty("canCollectPayment").GetBoolean(), row.GetProperty("canCollectPayment").GetBoolean());
        Assert.Equal(
            order.GetProperty("order").GetProperty("shipment").GetRawText(), row.GetProperty("shipment").GetRawText());
        Assert.Equal(
            order.GetProperty("customer").GetProperty("phoneNumber").GetString(),
            row.GetProperty("phoneNumber").GetString());
        Assert.Equal(Id(order.GetProperty("customer")), row.GetProperty("customerId").GetGuid());

        var counts = (await GetAsync($"{AdminOrders}/counts?search={Number(order)}", Token)).Data;
        Assert.All(counts.EnumerateObject(), count => Assert.Equal(
            count.Name.Equals(waitsFor, StringComparison.OrdinalIgnoreCase) ? 1 : 0, count.Value.GetInt32()));
    }

    private async Task<JsonElement> MoveAsync(Guid id, string status, string? note = null, object? shipment = null)
    {
        var result = await ChangeAsync(id, await ReadAsync(id), status, note, shipment);
        Assert.Equal(HttpStatusCode.OK, result.Status);
        return result.Data;
    }

    private Task<AuthResult> ChangeAsync(
        Guid id, JsonElement order, string? status, string? note = null, object? shipment = null, string? token = null) =>
        SendToAsync(
            HttpMethod.Patch,
            $"{AdminOrders}/{id}/status",
            token ?? Token,
            new { status, note, shipment, version = Version(order) });

    private Task<AuthResult> SetShipmentAsync(Guid id, JsonElement order, object? shipment) => SendToAsync(
        HttpMethod.Put, $"{AdminOrders}/{id}/shipment", Token, new { shipment, version = Version(order) });

    private Task<AuthResult> CollectAsync(Guid id, JsonElement order) => SendToAsync(
        HttpMethod.Post, $"{AdminOrders}/{id}/cash-collection", Token, new { version = Version(order) });

    private static string? Version(JsonElement order) => order.GetProperty("version").GetString();

    private static string Number(JsonElement order) => order.GetProperty("order").GetProperty("number").GetString()!;

    private static IEnumerable<string?> Next(JsonElement order) =>
        order.GetProperty("nextStatuses").EnumerateArray().Select(status => status.GetString());
}
