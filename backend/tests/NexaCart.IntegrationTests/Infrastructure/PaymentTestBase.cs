using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NexaCart.Application.Payments;
using NexaCart.Domain.Payments;

namespace NexaCart.IntegrationTests.Infrastructure;

/// <summary>Pays online orders with <see cref="TestGateway"/>. A piece costs 100, the delivery 60.</summary>
public abstract class PaymentTestBase : OrderTestBase
{
    protected const string AdminOrders = "/api/v1/admin/orders";
    private const string Webhooks = "/api/v1/payments/webhooks";

    private protected TestGateway Gateway { get; } = new();

    /// <summary>The same store, with a provider that does what a test wants.</summary>
    protected WebApplicationFactory<Program> App { get; }

    protected PaymentTestBase(ApiFactory factory)
        : base(factory) =>
        App = factory.WithWebHostBuilder(builder => builder
            .UseSetting("Payments:Provider", Gateway.Name)
            .ConfigureTestServices(services => services.AddSingleton<IPaymentGateway>(Gateway)));

    protected override ValueTask CleanUpAsync() => App.DisposeAsync();

    protected sealed record Waiting(Customer Customer, Guid VariantId, Guid OrderId, Guid PaymentId, Guid Reference);

    protected async Task<Waiting> StartAsync(string? coupon = null)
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
        return new Waiting(customer, variantId, Id(placed.Data), paymentId, Gateway.Requests.Last().Reference);
    }

    protected async Task<Guid> CheckoutAsync(Customer customer, Guid orderId)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/payments/checkout")
        {
            Content = JsonContent.Create(new { orderId })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", customer.Token);
        var started = await SendAsync(request, App);
        Assert.Equal(HttpStatusCode.OK, started.Status);
        return Id(started.Data);
    }

    protected static PaymentNotification Paid(Waiting order) => new(
        $"evt-{order.Reference:N}-paid", order.Reference, PaymentStatus.Paid, 160, "EGP", $"txn-{order.Reference:N}");

    protected Task<AuthResult> SendAsync(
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

        return SendAsync(request, App);
    }

    /// <summary>Does what employees do, one step after the other.</summary>
    protected async Task<JsonElement> MoveAsync(Guid orderId, params string[] statuses)
    {
        foreach (var status in statuses)
        {
            var moved = await SendToAsync(HttpMethod.Patch, $"{AdminOrders}/{orderId}/status", Token, new
            {
                status,
                version = (await ReadOrderAsync(orderId)).GetProperty("version").GetString(),
                note = "Test",
                shipment = new { carrierName = "Fast" }
            });
            Assert.Equal(HttpStatusCode.OK, moved.Status);
        }

        return await ReadOrderAsync(orderId);
    }

    protected async Task<JsonElement> ReadOrderAsync(Guid orderId) =>
        (await GetAsync($"{AdminOrders}/{orderId}", Token)).Data;

    /// <summary>With the provider of <see cref="App"/>.</summary>
    protected Task<AuthResult> RefundAsync(
        Guid paymentId, decimal amount, Guid? returnRequestId = null, Guid? key = null, string? token = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/admin/payments/{paymentId}/refunds")
        {
            Content = JsonContent.Create(new { amount, reason = "Test", returnRequestId })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token ?? Token);
        request.Headers.Add("Idempotency-Key", $"{key ?? Guid.NewGuid()}");
        return SendAsync(request, App);
    }
}
