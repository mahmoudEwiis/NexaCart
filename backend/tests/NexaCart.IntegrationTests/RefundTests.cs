using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NexaCart.Application.Payments;
using NexaCart.Application.Users;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

/// <summary>Money that goes back. Every order here costs 160.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class RefundTests(ApiFactory factory) : PaymentTestBase(factory)
{
    [Fact]
    public async Task Refunds_together_are_never_more_than_the_payment()
    {
        var order = await PayAsync();

        var first = await RefundAsync(order.PaymentId, 60.5m);
        Assert.Equal((HttpStatusCode.OK, "Completed"), (first.Status, Status(first.Data)));
        AssertError(await RefundAsync(order.PaymentId, 100), HttpStatusCode.UnprocessableEntity, "refund_too_high");
        Assert.Equal(99.5m, (await PaymentAsync(order)).GetProperty("refundable").GetDecimal());

        Assert.Equal(HttpStatusCode.OK, (await RefundAsync(order.PaymentId, 99.5m)).Status);
        AssertError(await RefundAsync(order.PaymentId, 0.01m), HttpStatusCode.UnprocessableEntity, "refund_too_high");

        var request = Gateway.Refunds.First();
        Assert.Equal((60.5m, "EGP", $"txn-{order.Reference:N}"),
            (request.Amount, request.Currency, request.TransactionReference));
        Assert.Equal(2, Gateway.Refunds.Count);
        var seen = (await GetAsync($"{Orders}/{order.OrderId}", order.Customer.Token)).Data.GetProperty("refunds");
        Assert.Equal([60.5m, 99.5m], seen.EnumerateArray().Select(refund => refund.GetProperty("amount").GetDecimal()));
        Assert.DoesNotContain("reason", seen.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Refunds_at_the_same_moment_know_of_each_other()
    {
        var order = await PayAsync();

        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => RefundAsync(order.PaymentId, 100)));

        Assert.Single(results, result => result.Status == HttpStatusCode.OK);
        Assert.Single(Gateway.Refunds);
    }

    [Fact]
    public async Task Same_key_is_the_same_refund()
    {
        var order = await PayAsync();
        var key = Guid.NewGuid();

        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => RefundAsync(order.PaymentId, 50, key: key)));

        Assert.All(results, result => Assert.Equal(HttpStatusCode.OK, result.Status));
        Assert.Single(results.Select(result => Id(result.Data)).Distinct());
        Assert.Equal(110, (await PaymentAsync(order)).GetProperty("refundable").GetDecimal());
        AssertError(
            await RefundAsync(order.PaymentId, 60, key: key), HttpStatusCode.Conflict, "idempotency_key_used");
    }

    [Fact]
    public async Task Refused_refund_leaves_the_money_with_the_payment()
    {
        var order = await PayAsync();
        Gateway.RefusesRefunds = true;

        Assert.Equal("Failed", Status((await RefundAsync(order.PaymentId, 160)).Data));

        Assert.Equal(160, (await PaymentAsync(order)).GetProperty("refundable").GetDecimal());
        Gateway.RefusesRefunds = false;
        Assert.Equal("Completed", Status((await RefundAsync(order.PaymentId, 160)).Data));
    }

    [Fact]
    public async Task Refund_without_an_answer_is_asked_for_again()
    {
        var order = await PayAsync();
        Gateway.IsDown = true;
        Assert.Equal("Pending", Status((await RefundAsync(order.PaymentId, 160)).Data));
        // It may be on its way, so it can't be promised twice.
        AssertError(await RefundAsync(order.PaymentId, 1), HttpStatusCode.UnprocessableEntity, "refund_too_high");
        Gateway.IsDown = false;

        await ProcessAsync();
        Assert.Single(RefundsOf(order));
        await WithDatabaseAsync(db => db.Refunds
            .Where(refund => refund.PaymentId == order.PaymentId)
            .ExecuteUpdateAsync(
                set => set.SetProperty(refund => refund.LastTriedAt, DateTimeOffset.UtcNow.AddMinutes(-3)),
                Cancellation));
        await Task.WhenAll(ProcessAsync(), ProcessAsync());

        var requests = RefundsOf(order);
        Assert.Equal(2, requests.Count);
        Assert.Single(requests.Select(request => request.Reference).Distinct());
        Assert.Equal(["Completed"], await RefundStatusesAsync(order));
    }

    [Fact]
    public async Task Cancelled_order_is_refunded_without_an_employee()
    {
        var order = await PayAsync();
        await RefundAsync(order.PaymentId, 10);
        await SendToAsync(HttpMethod.Post, $"{Orders}/{order.OrderId}/cancel", order.Customer.Token, new { });
        Assert.True((await PaymentAsync(order)).GetProperty("refundDue").GetBoolean());
        Assert.Contains(order.OrderId, await FindDueAsync());

        await Task.WhenAll(ProcessAsync(), ProcessAsync());

        Assert.Equal([10m, 150m], RefundsOf(order).Select(request => request.Amount));
        var payment = await PaymentAsync(order);
        Assert.False(payment.GetProperty("refundDue").GetBoolean());
        Assert.Equal(JsonValueKind.Null, payment.GetProperty("refunds")[1].GetProperty("userName").ValueKind);
        Assert.DoesNotContain(order.OrderId, await FindDueAsync());
    }

    [Fact]
    public async Task Refused_automatic_refund_waits_for_an_employee()
    {
        var order = await PayAsync();
        await SendToAsync(HttpMethod.Post, $"{Orders}/{order.OrderId}/cancel", order.Customer.Token, new { });
        Gateway.RefusesRefunds = true;

        await ProcessAsync();
        await ProcessAsync();

        Assert.Single(RefundsOf(order));
        Assert.Contains(order.OrderId, await FindDueAsync());
    }

    [Fact]
    public async Task Refused_delivery_of_a_paid_order_waits_for_an_employee()
    {
        var order = await PayAsync();
        await MoveAsync(order.OrderId, "Processing", "Shipped", "Returned");

        await ProcessAsync();

        Assert.Empty(RefundsOf(order));
        Assert.Contains(order.OrderId, await FindDueAsync());
        await RefundAsync(order.PaymentId, 100);
        Assert.DoesNotContain(order.OrderId, await FindDueAsync());
    }

    [Fact]
    public async Task Collected_cash_is_a_payment_that_can_go_back()
    {
        var customer = await NewCustomerAsync();
        await AddToCartAsync(customer, await AddForSaleAsync(stock: 5));
        var orderId = Id((await PlaceAsync(customer, 160)).Data);
        var delivered = await MoveAsync(orderId, "Confirmed", "Processing", "Shipped", "Delivered");
        Assert.Empty(delivered.GetProperty("payments").EnumerateArray());

        var collected = await SendToAsync(
            HttpMethod.Post,
            $"{AdminOrders}/{orderId}/cash-collection",
            Token,
            new { version = delivered.GetProperty("version").GetString() });

        var payment = collected.Data.GetProperty("payments")[0];
        Assert.Equal(("Cash", "Paid", 160m), (
            payment.GetProperty("provider").GetString(), Status(payment), payment.GetProperty("refundable").GetDecimal()));
        Assert.Equal("Completed", Status((await RefundAsync(Id(payment), 100)).Data));
        AssertError(await RefundAsync(Id(payment), 61), HttpStatusCode.UnprocessableEntity, "refund_too_high");
        Assert.Empty(Gateway.Refunds);
    }

    [Fact]
    public async Task Impossible_refunds_are_refused()
    {
        var unpaid = await StartAsync();
        AssertError(await RefundAsync(unpaid.PaymentId, 10), HttpStatusCode.Conflict, "payment_not_refundable");
        AssertError(await RefundAsync(Guid.NewGuid(), 10), HttpStatusCode.NotFound, "payment_not_found");

        var order = await PayAsync();
        AssertError(await RefundAsync(order.PaymentId, 0), HttpStatusCode.BadRequest, "validation_failed");
        AssertError(await RefundAsync(order.PaymentId, 1.001m), HttpStatusCode.BadRequest, "validation_failed");
        // Handling orders is not enough to give money away.
        var employee = (await SignInAsAsync(Roles.OrderManager)).AccessToken;
        Assert.Equal(HttpStatusCode.Forbidden, (await RefundAsync(order.PaymentId, 10, token: employee)).Status);
        Assert.Empty(RefundsOf(order));
    }

    private async Task<Waiting> PayAsync()
    {
        var order = await StartAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(Paid(order))).Status);
        return order;
    }

    private async Task<JsonElement> PaymentAsync(Waiting order) =>
        (await ReadOrderAsync(order.OrderId)).GetProperty("payments").EnumerateArray()
            .Single(payment => Id(payment) == order.PaymentId);

    private async Task<List<string?>> RefundStatusesAsync(Waiting order) =>
        [.. (await PaymentAsync(order)).GetProperty("refunds").EnumerateArray().Select(Status)];

    /// <summary>Other tests can leave refunds behind that this gateway gets too.</summary>
    private List<PaymentRefundRequest> RefundsOf(Waiting order) =>
        [.. Gateway.Refunds.Where(request => request.TransactionReference == $"txn-{order.Reference:N}")];

    private async Task<List<Guid>> FindDueAsync() =>
        [.. (await GetAsync($"{AdminOrders}?pageSize=100&refundDue=true", Token)).Data
            .GetProperty("items").EnumerateArray().Select(Id)];

    private async Task ProcessAsync()
    {
        await using var scope = App.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IRefundService>().ProcessAsync(Cancellation);
    }

    private static string? Status(JsonElement item) => item.GetProperty("status").GetString();
}
