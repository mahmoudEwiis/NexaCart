using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NexaCart.Application.Payments;
using NexaCart.Domain.Orders;
using NexaCart.Domain.Payments;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

/// <summary>What the providers report, and what happens when they don't. A piece costs 100, the delivery 60.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class PaymentWebhookTests : OrderTestBase
{
    private const string Webhooks = "/api/v1/payments/webhooks";

    private readonly TestGateway _gateway = new();
    private readonly WebApplicationFactory<Program> _app;

    public PaymentWebhookTests(ApiFactory factory)
        : base(factory) =>
        _app = factory.WithWebHostBuilder(builder => builder
            .UseSetting("Payments:Provider", _gateway.Name)
            .ConfigureTestServices(services => services.AddSingleton<IPaymentGateway>(_gateway)));

    protected override ValueTask CleanUpAsync() => _app.DisposeAsync();

    private sealed record Waiting(Customer Customer, int VariantId, int OrderId, int PaymentId, Guid Reference);

    [Fact]
    public async Task Same_message_counts_once()
    {
        var order = await StartAsync();
        var paid = Paid(order);

        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => SendAsync(paid)));
        Assert.All(results, result => Assert.Equal(HttpStatusCode.NoContent, result.Status));
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(paid)).Status);

        await AssertPaymentAsync(order, PaymentStatus.Paid, refundDue: false);
        Assert.Equal(["Pending", "Confirmed"], await HistoryAsync(order));
        await AssertStockAsync(order.VariantId, onHand: 5, reserved: 1);
        await WithDatabaseAsync(async db =>
        {
            Assert.Equal(1, await db.PaymentEvents.CountAsync(e => e.PaymentId == order.PaymentId, Cancellation));
            Assert.NotNull((await db.Orders.SingleAsync(o => o.Id == order.OrderId, Cancellation)).PaidAt);
        });
    }

    [Fact]
    public async Task Unsigned_message_changes_nothing()
    {
        var order = await StartAsync();

        AssertError(await SendAsync(Paid(order), signature: null), HttpStatusCode.Unauthorized, "invalid_signature");
        AssertError(await SendAsync(Paid(order), signature: "wrong"), HttpStatusCode.Unauthorized, "invalid_signature");
        // Nobody outside of the process has the key of the fake provider, which every environment has.
        AssertError(
            await SendAsync(Paid(order), provider: "Fake"), HttpStatusCode.Unauthorized, "invalid_signature");
        AssertError(
            await SendAsync(Paid(order), provider: "Nobody"), HttpStatusCode.NotFound, "payment_provider_not_found");

        await AssertPaymentAsync(order, PaymentStatus.Pending, refundDue: false);
        Assert.Equal(["Pending"], await HistoryAsync(order));
    }

    [Fact]
    public async Task Message_about_something_else_is_accepted_and_ignored()
    {
        var order = await StartAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(null)).Status);
        Assert.Equal(
            HttpStatusCode.NoContent, (await SendAsync(Paid(order) with { Reference = Guid.NewGuid() })).Status);

        await AssertPaymentAsync(order, PaymentStatus.Pending, refundDue: false);
    }

    [Theory]
    [InlineData(159, "EGP")]
    [InlineData(160, "USD")]
    public async Task Wrong_amount_confirms_nothing(int amount, string currency)
    {
        var order = await StartAsync();

        await SendAsync(Paid(order) with { Amount = amount, Currency = currency });

        await AssertPaymentAsync(order, PaymentStatus.Pending, refundDue: false);
        Assert.Equal(["Pending"], await HistoryAsync(order));
    }

    [Fact]
    public async Task Refused_customer_can_try_again()
    {
        var order = await StartAsync();
        await SendAsync(Paid(order) with { Outcome = PaymentStatus.Failed });
        await AssertPaymentAsync(order, PaymentStatus.Failed, refundDue: false);

        var second = order with { PaymentId = await CheckoutAsync(order.Customer, order.OrderId) };
        Assert.NotEqual(order.PaymentId, second.PaymentId);
        second = second with { Reference = _gateway.Requests.Last().Reference };
        await SendAsync(Paid(second));
        // An old message that comes late doesn't take it back.
        await SendAsync(Paid(second) with { Outcome = PaymentStatus.Failed });
        await AssertPaymentAsync(second, PaymentStatus.Paid, refundDue: false);

        // The first attempt worked after all, so the customer paid twice.
        await SendAsync(Paid(order));
        await AssertPaymentAsync(order, PaymentStatus.Paid, refundDue: true);
        await AssertPaymentAsync(second, PaymentStatus.Paid, refundDue: false);
        Assert.Equal(["Pending", "Confirmed"], await HistoryAsync(order));
    }

    [Fact]
    public async Task Unpaid_order_is_cancelled_after_its_time()
    {
        var overdue = await StartAsync();
        var inTime = await StartAsync();
        await ExpireAsync(overdue);

        // Several servers can look at the same moment.
        await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => CancelOverdueAsync()));

        Assert.Equal(["Pending", "Cancelled"], await HistoryAsync(overdue));
        await AssertPaymentAsync(overdue, PaymentStatus.Failed, refundDue: false);
        await AssertStockAsync(overdue.VariantId, onHand: 5, reserved: 0);
        Assert.Equal(["Pending"], await HistoryAsync(inTime));
        await AssertStockAsync(inTime.VariantId, onHand: 5, reserved: 1);
    }

    [Fact]
    public async Task Late_payment_brings_the_order_back()
    {
        var code = await AddCouponAsync();
        var order = await StartAsync(code);
        await ExpireAsync(order);
        await CancelOverdueAsync();
        Assert.Equal(0, await CountCouponAsync(code));

        await SendAsync(Paid(order) with { Amount = 150 });

        Assert.Equal(["Pending", "Cancelled", "Confirmed"], await HistoryAsync(order));
        await AssertPaymentAsync(order, PaymentStatus.Paid, refundDue: false);
        await AssertStockAsync(order.VariantId, onHand: 5, reserved: 1);
        Assert.Equal(1, await CountCouponAsync(code));
    }

    [Fact]
    public async Task Late_payment_goes_back_when_the_stock_is_gone()
    {
        var order = await StartAsync();
        await ExpireAsync(order);
        await CancelOverdueAsync();
        Assert.Equal(HttpStatusCode.OK, (await AdjustAsync(order.VariantId, "StockAdjustmentDecrease", 5, "Lost")).Status);

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(Paid(order))).Status);
        await SendAsync(Paid(order));

        Assert.Equal(["Pending", "Cancelled"], await HistoryAsync(order));
        await AssertPaymentAsync(order, PaymentStatus.Paid, refundDue: true);
        await AssertStockAsync(order.VariantId, onHand: 0, reserved: 0);
    }

    [Fact]
    public async Task Late_payment_goes_back_when_the_coupon_is_used_up()
    {
        var code = await AddCouponAsync();
        var order = await StartAsync(code);
        await ExpireAsync(order);
        await CancelOverdueAsync();
        await StartAsync(code);

        await SendAsync(Paid(order) with { Amount = 150 });

        await AssertPaymentAsync(order, PaymentStatus.Paid, refundDue: true);
        await AssertStockAsync(order.VariantId, onHand: 5, reserved: 0);
        Assert.Equal(1, await CountCouponAsync(code));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Customer_who_cancels_gets_the_money_back(bool paidFirst)
    {
        var order = await StartAsync();
        if (paidFirst)
        {
            await SendAsync(Paid(order));
        }

        await CancelAsync(order);
        await SendAsync(Paid(order));

        Assert.Equal("Cancelled", (await HistoryAsync(order))[^1]);
        await AssertPaymentAsync(order, PaymentStatus.Paid, refundDue: true);
        await AssertStockAsync(order.VariantId, onHand: 5, reserved: 0);
    }

    [Fact]
    public async Task Cancelling_and_paying_at_the_same_moment_never_loses_the_money()
    {
        for (var round = 0; round < 5; round++)
        {
            var order = await StartAsync();

            var payment = SendAsync(Paid(order));
            var cancelled = SendToAsync(
                HttpMethod.Post, $"{Orders}/{order.OrderId}/cancel", order.Customer.Token, new { });
            Assert.Equal(HttpStatusCode.NoContent, (await payment).Status);

            var isCancelled = (await cancelled).Status == HttpStatusCode.OK;
            Assert.Equal(isCancelled ? "Cancelled" : "Confirmed", (await HistoryAsync(order))[^1]);
            await AssertPaymentAsync(order, PaymentStatus.Paid, refundDue: isCancelled);
            await AssertStockAsync(order.VariantId, onHand: 5, reserved: isCancelled ? 0 : 1);
        }
    }

    private async Task<Waiting> StartAsync(string? coupon = null)
    {
        var variantId = await AddForSaleAsync(stock: 5);
        var customer = await NewCustomerAsync();
        await AddToCartAsync(customer, variantId);
        if (coupon is not null)
        {
            var applied = await SendToAsync(HttpMethod.Put, $"{Cart}/coupon", customer.Token, new { code = coupon });
            Assert.Equal(HttpStatusCode.OK, applied.Status);
        }

        var placed = await PlaceAsync(customer, coupon is null ? 160 : 150, paymentMethod: "Online");
        Assert.Equal(HttpStatusCode.Created, placed.Status);
        var paymentId = await CheckoutAsync(customer, Id(placed.Data));
        return new Waiting(customer, variantId, Id(placed.Data), paymentId, _gateway.Requests.Last().Reference);
    }

    private async Task<int> CheckoutAsync(Customer customer, int orderId)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/payments/checkout")
        {
            Content = JsonContent.Create(new { orderId })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", customer.Token);
        var started = await SendAsync(request, _app);
        Assert.Equal(HttpStatusCode.OK, started.Status);
        return Id(started.Data);
    }

    private static PaymentNotification Paid(Waiting order) => new(
        $"evt-{order.Reference:N}-paid", order.Reference, PaymentStatus.Paid, 160, "EGP", $"txn-{order.Reference:N}");

    private Task<AuthResult> SendAsync(
        PaymentNotification? notification, string? signature = TestGateway.Signature, string provider = "test")
    {
        // The first message of a payment and one with another outcome are two messages.
        var message = notification is { Outcome: PaymentStatus.Failed }
            ? notification with { EventId = $"{notification.EventId}-failed" }
            : notification;
        var request = new HttpRequestMessage(HttpMethod.Post, $"{Webhooks}/{provider}")
        {
            Content = JsonContent.Create(message, options: System.Text.Json.JsonSerializerOptions.Default)
        };
        if (signature is not null)
        {
            request.Headers.Add(TestGateway.SignatureHeader, signature);
        }

        return SendAsync(request, _app);
    }

    private async Task CancelAsync(Waiting order) => Assert.Equal(
        HttpStatusCode.OK,
        (await SendToAsync(
            HttpMethod.Post, $"{Orders}/{order.OrderId}/cancel", order.Customer.Token, new { })).Status);

    private Task ExpireAsync(Waiting order) => WithDatabaseAsync(db => db.Orders
        .Where(stored => stored.Id == order.OrderId)
        .ExecuteUpdateAsync(
            set => set.SetProperty(stored => stored.ReservationExpiresAt, DateTimeOffset.UtcNow.AddSeconds(-1)),
            Cancellation));

    private async Task CancelOverdueAsync()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IPaymentDeadlines>().CancelOverdueAsync(Cancellation);
    }

    private async Task<string> AddCouponAsync()
    {
        var code = $"PAY{Guid.NewGuid():N}"[..16].ToUpperInvariant();
        var added = await SendToAsync(HttpMethod.Post, "/api/v1/admin/coupons", Token, new
        {
            code,
            discountType = "FixedAmount",
            discountValue = 10,
            totalUsageLimit = 1
        });
        Assert.Equal(HttpStatusCode.Created, added.Status);
        return code;
    }

    private async Task<int> CountCouponAsync(string code)
    {
        var count = 0;
        await WithDatabaseAsync(async db =>
        {
            var coupon = await db.Coupons.SingleAsync(coupon => coupon.Code == code, Cancellation);
            count = coupon.UsedCount;
            Assert.Equal(count, await db.CouponUsages.CountAsync(usage => usage.CouponId == coupon.Id, Cancellation));
        });
        return count;
    }

    private async Task<List<string>> HistoryAsync(Waiting order)
    {
        var read = await GetAsync($"{Orders}/{order.OrderId}", order.Customer.Token);
        var steps = read.Data.GetProperty("history").EnumerateArray()
            .Select(step => step.GetProperty("status").GetString()!).ToList();
        Assert.Equal(steps[^1], read.Data.GetProperty("status").GetString());
        Assert.True(Enum.TryParse<OrderStatus>(steps[^1], out _));
        return steps;
    }

    private Task AssertPaymentAsync(Waiting order, PaymentStatus status, bool refundDue) => WithDatabaseAsync(async db =>
    {
        var payment = await db.Payments.SingleAsync(payment => payment.Id == order.PaymentId, Cancellation);
        Assert.Equal((status, refundDue), (payment.Status, payment.RefundDueAt is not null));
        Assert.Equal(status == PaymentStatus.Paid, payment.PaidAt is not null);
    });
}
