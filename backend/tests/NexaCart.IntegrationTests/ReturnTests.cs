using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Users;
using NexaCart.Domain.Orders;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

/// <summary>Customers give delivered pieces back. A piece costs 100, the delivery 60.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class ReturnTests(ApiFactory factory) : PaymentTestBase(factory)
{
    private const string Returns = "/api/v1/returns";
    private const string AdminReturns = "/api/v1/admin/returns";

    private sealed record Delivered(Customer Customer, Guid VariantId, Guid OrderId, Guid ItemId);

    [Fact]
    public async Task Return_goes_from_the_request_to_the_refund()
    {
        var order = await DeliverAsync(quantity: 3);
        var before = await OrderAsync(order);
        Assert.Equal(3, Returnable(before));
        Assert.InRange(
            before.GetProperty("returnBefore").GetDateTimeOffset(),
            DateTimeOffset.UtcNow.AddDays(14).AddMinutes(-5),
            DateTimeOffset.UtcNow.AddDays(14));

        var requested = await RequestAsync(order, 2);
        Assert.Equal(HttpStatusCode.Created, requested.Status);
        Assert.Equal(200, requested.Data.GetProperty("itemsValue").GetDecimal());
        Assert.Equal(0, Returnable(await OrderAsync(order)));
        AssertError(await RequestAsync(order, 1), HttpStatusCode.Conflict, "return_already_open");
        var id = Id(requested.Data);
        await AssertStepAsync(id, "requested", owed: 0);

        AssertError(await ReceiveReturnAsync(id, 1), HttpStatusCode.Conflict, "return_status_not_allowed");
        Assert.Equal(HttpStatusCode.OK, (await DecideAsync(id, "approve", " Send it to the shop ")).Status);
        Assert.Equal("Send it to the shop", (await ReadAsync(order, id)).GetProperty("answer").GetString());
        await AssertStepAsync(id, "approved", owed: 0);
        AssertError(await ReceiveReturnAsync(id, 3), HttpStatusCode.UnprocessableEntity, "restock_too_high");
        // One of the two is broken.
        Assert.Equal(HttpStatusCode.OK, (await ReceiveReturnAsync(id, 1)).Status);
        await AssertStockAsync(order.VariantId, onHand: 8, reserved: 0);
        AssertError(await ReceiveReturnAsync(id, 1), HttpStatusCode.Conflict, "return_status_not_allowed");

        // Nobody has to give back what the store didn't get.
        await AssertStepAsync(id, null, owed: 200);
        var paymentId = await CollectAsync(order.OrderId);
        await AssertStepAsync(id, "refundDue", owed: 200);
        Assert.Equal(HttpStatusCode.OK, (await RefundAsync(paymentId, 150, returnRequestId: id)).Status);
        await AssertStepAsync(id, null, owed: 50);
        Assert.Equal(HttpStatusCode.OK, (await RefundAsync(paymentId, 50, returnRequestId: id)).Status);
        await AssertStepAsync(id, null, owed: 0);
        var done = await ReadAsync(order, id);
        Assert.Equal(("Received", 200m, false), (
            done.GetProperty("status").GetString(),
            done.GetProperty("refundedAmount").GetDecimal(),
            done.GetProperty("canCancel").GetBoolean()));

        // The order stays delivered, and the third piece can still go back.
        var after = await OrderAsync(order);
        Assert.Equal("Delivered", after.GetProperty("status").GetString());
        Assert.Equal(1, Returnable(after));
        AssertError(await RequestAsync(order, 2), HttpStatusCode.UnprocessableEntity, "return_quantity_too_high");
        Assert.Equal(HttpStatusCode.Created, (await RequestAsync(order, 1)).Status);
    }

    [Fact]
    public async Task Requests_at_the_same_moment_open_one_return()
    {
        var order = await DeliverAsync(quantity: 3);

        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => RequestAsync(order, 1)));

        Assert.Single(results, result => result.Status == HttpStatusCode.Created);
        Assert.Equal(4, results.Count(result => result.Status == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Rejected_and_cancelled_returns_free_the_pieces()
    {
        var order = await DeliverAsync(quantity: 1);
        var rejected = Id((await RequestAsync(order, 1)).Data);
        Assert.Equal(HttpStatusCode.BadRequest, (await DecideAsync(rejected, "reject", " ")).Status);
        Assert.Equal(HttpStatusCode.OK, (await DecideAsync(rejected, "reject", "It was worn")).Status);

        var cancelled = Id((await RequestAsync(order, 1)).Data);
        await DecideAsync(cancelled, "approve", null);
        Assert.Equal(HttpStatusCode.OK, (await CancelAsync(order, cancelled)).Status);
        AssertError(await CancelAsync(order, cancelled), HttpStatusCode.Conflict, "return_status_not_allowed");

        Assert.Equal(1, Returnable(await OrderAsync(order)));
        var mine = (await GetAsync($"{Returns}?orderId={order.OrderId}", order.Customer.Token)).Data;
        Assert.Equal([cancelled, rejected], mine.GetProperty("items").EnumerateArray().Select(Id));
        await AssertStockAsync(order.VariantId, onHand: 9, reserved: 0);
    }

    [Fact]
    public async Task Only_a_recent_delivery_can_be_returned()
    {
        var customer = await NewCustomerAsync();
        await AddToCartAsync(customer, await AddForSaleAsync(stock: 5));
        var placed = (await PlaceAsync(customer, 160)).Data;
        var waiting = new Delivered(customer, Guid.Empty, Id(placed), Id(placed.GetProperty("items")[0]));
        AssertError(await RequestAsync(waiting, 1), HttpStatusCode.Conflict, "order_not_returnable");

        var order = await DeliverAsync(quantity: 1);
        await WithDatabaseAsync(db => db.Set<OrderStatusChange>()
            .Where(step => step.OrderId == order.OrderId && step.NewStatus == OrderStatus.Delivered)
            .ExecuteUpdateAsync(
                set => set.SetProperty(step => step.CreatedAt, DateTimeOffset.UtcNow.AddDays(-14).AddMinutes(-1)),
                Cancellation));
        AssertError(await RequestAsync(order, 1), HttpStatusCode.Conflict, "order_not_returnable");
        var seen = await OrderAsync(order);
        Assert.Equal(JsonValueKind.Null, seen.GetProperty("returnBefore").ValueKind);
        Assert.Equal(0, Returnable(seen));
    }

    [Fact]
    public async Task Returns_belong_to_their_customer()
    {
        var order = await DeliverAsync(quantity: 1);
        var other = await DeliverAsync(quantity: 1);
        var id = Id((await RequestAsync(order, 1)).Data);

        AssertError(
            await RequestAsync(order with { Customer = other.Customer }, 1), HttpStatusCode.NotFound, "order_not_found");
        AssertError(
            await RequestAsync(other with { ItemId = order.ItemId }, 1),
            HttpStatusCode.UnprocessableEntity,
            "return_quantity_too_high");
        AssertError(
            await GetAsync($"{Returns}/{id}", other.Customer.Token), HttpStatusCode.NotFound, "return_not_found");
        AssertError(await CancelAsync(other, id), HttpStatusCode.NotFound, "return_not_found");
        Assert.Equal(HttpStatusCode.Forbidden, (await GetAsync(AdminReturns, order.Customer.Token)).Status);
        Assert.Equal(
            HttpStatusCode.Forbidden, (await GetAsync($"{AdminReturns}/counts", order.Customer.Token)).Status);
    }

    [Fact]
    public async Task Employees_find_returns_and_do_not_overwrite_each_other()
    {
        var order = await DeliverAsync(quantity: 1);
        var id = Id((await RequestAsync(order, 1)).Data);
        var number = (await ReadAsync(order, id)).GetProperty("orderNumber").GetString();
        var employee = (await SignInAsAsync(Roles.OrderManager)).AccessToken;

        var found = (await GetAsync($"{AdminReturns}?search={number}&status=Requested", employee)).Data.GetProperty("items");
        Assert.Equal([id], found.EnumerateArray().Select(item => Id(item.GetProperty("return"))));
        Assert.Equal("Sara Ali", found[0].GetProperty("customer").GetProperty("fullName").GetString());
        Assert.Equal(
            (await OrderAsync(order)).GetProperty("items")[0].GetProperty("image").GetRawText(),
            found[0].GetProperty("return").GetProperty("items")[0].GetProperty("image").GetRawText());
        Assert.Equal(
            0, (await GetAsync($"{AdminReturns}?search={number}&status=Approved", employee)).Data
                .GetProperty("totalCount").GetInt32());

        var version = found[0].GetProperty("version").GetString();
        Assert.Equal(HttpStatusCode.OK, (await DecideAsync(id, "approve", null, version)).Status);
        AssertError(await DecideAsync(id, "reject", "No", version), HttpStatusCode.Conflict, "return_changed");
    }

    [Fact]
    public async Task Request_and_refund_have_to_make_sense()
    {
        var order = await DeliverAsync(quantity: 2);
        var token = order.Customer.Token;
        var item = new { orderItemId = order.ItemId, quantity = 1 };
        object[] bodies =
        [
            new { orderId = order.OrderId, reason = "Damaged", items = Array.Empty<object>() },
            new { orderId = order.OrderId, reason = "Damaged", items = new[] { item, item } },
            new { orderId = order.OrderId, reason = "Damaged", items = new[] { item with { quantity = 0 } } },
            new { orderId = order.OrderId, reason = "Other", items = new[] { item } },
            new { orderId = order.OrderId, reason = "Boredom", items = new[] { item } },
            new { orderId = order.OrderId, items = new[] { item } }
        ];
        foreach (var body in bodies)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await SendToAsync(HttpMethod.Post, Returns, token, body)).Status);
        }

        // The money waits for the items.
        var id = Id((await RequestAsync(order, 1)).Data);
        var paymentId = await CollectAsync(order.OrderId);
        AssertError(
            await RefundAsync(paymentId, 100, returnRequestId: id),
            HttpStatusCode.UnprocessableEntity,
            "return_not_received");
    }

    /// <summary>The return is found and counted where it waits, and only there.</summary>
    private async Task AssertStepAsync(Guid id, string? waitsFor, decimal owed)
    {
        var read = (await GetAsync($"{AdminReturns}/{id}", Token)).Data;
        Assert.Equal(owed, read.GetProperty("owed").GetDecimal());
        Assert.Equal(waitsFor == "refundDue", read.GetProperty("refundDue").GetBoolean());

        var search = $"search={read.GetProperty("return").GetProperty("orderNumber").GetString()}";
        foreach (var due in new[] { true, false })
        {
            var found = (await GetAsync($"{AdminReturns}?{search}&refundDue={due}", Token)).Data;
            Assert.Equal(due == (waitsFor == "refundDue") ? 1 : 0, found.GetProperty("totalCount").GetInt32());
        }

        var counts = (await GetAsync($"{AdminReturns}/counts?{search}", Token)).Data;
        Assert.All(
            counts.EnumerateObject(),
            count => Assert.Equal(count.Name == waitsFor ? 1 : 0, count.Value.GetInt32()));
    }

    private async Task<Delivered> DeliverAsync(int quantity)
    {
        var variantId = await AddForSaleAsync(stock: 10);
        var customer = await NewCustomerAsync();
        await AddToCartAsync(customer, variantId, quantity);
        var placed = (await PlaceAsync(customer, (quantity * 100) + 60)).Data;
        await MoveAsync(Id(placed), "Confirmed", "Processing", "Shipped", "Delivered");
        return new Delivered(customer, variantId, Id(placed), Id(placed.GetProperty("items")[0]));
    }

    private async Task<Guid> CollectAsync(Guid orderId)
    {
        var collected = await SendToAsync(
            HttpMethod.Post,
            $"{AdminOrders}/{orderId}/cash-collection",
            Token,
            new { version = (await ReadOrderAsync(orderId)).GetProperty("version").GetString() });
        return Id(collected.Data.GetProperty("payments")[0]);
    }

    private Task<AuthResult> RequestAsync(Delivered order, int quantity) =>
        SendToAsync(HttpMethod.Post, Returns, order.Customer.Token, new
        {
            orderId = order.OrderId,
            reason = "Damaged",
            items = new[] { new { orderItemId = order.ItemId, quantity } }
        });

    private Task<AuthResult> CancelAsync(Delivered order, Guid id) =>
        SendToAsync(HttpMethod.Post, $"{Returns}/{id}/cancel", order.Customer.Token);

    private async Task<AuthResult> DecideAsync(Guid id, string decision, string? answer, string? version = null) =>
        await SendToAsync(
            HttpMethod.Post,
            $"{AdminReturns}/{id}/{decision}",
            Token,
            new { answer, version = version ?? await VersionAsync(id) });

    private async Task<AuthResult> ReceiveReturnAsync(Guid id, int restocked)
    {
        var item = (await GetAsync($"{AdminReturns}/{id}", Token)).Data.GetProperty("return").GetProperty("items")[0];
        return await SendToAsync(HttpMethod.Post, $"{AdminReturns}/{id}/receive", Token, new
        {
            version = await VersionAsync(id),
            restock = new[] { new { id = Id(item), quantity = restocked } }
        });
    }

    private async Task<string?> VersionAsync(Guid id) =>
        (await GetAsync($"{AdminReturns}/{id}", Token)).Data.GetProperty("version").GetString();

    private async Task<JsonElement> ReadAsync(Delivered order, Guid id) =>
        (await GetAsync($"{Returns}/{id}", order.Customer.Token)).Data;

    private async Task<JsonElement> OrderAsync(Delivered order) =>
        (await GetAsync($"{Orders}/{order.OrderId}", order.Customer.Token)).Data;

    private static int Returnable(JsonElement order) =>
        order.GetProperty("items")[0].GetProperty("returnableQuantity").GetInt32();
}
