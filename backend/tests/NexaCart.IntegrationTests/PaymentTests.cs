using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NexaCart.Application.Payments;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

/// <summary>Starts online payments. A piece costs 100, the delivery 60.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class PaymentTests(ApiFactory factory) : OrderTestBase(factory)
{
    private const string Payments = "/api/v1/payments";

    [Fact]
    public async Task Online_order_waits_for_its_payment()
    {
        var variantId = await AddForSaleAsync(stock: 5);
        var customer = await NewCustomerAsync();
        await AddToCartAsync(customer, variantId, 2);
        Assert.Equal(["CashOnDelivery", "Online"], MethodsOf(await PreviewAsync(customer)));

        var before = DateTimeOffset.UtcNow;
        var placed = await PlaceAsync(customer, 260, paymentMethod: "Online");

        Assert.Equal(HttpStatusCode.Created, placed.Status);
        Assert.Equal("Pending", placed.Data.GetProperty("status").GetString());
        var payBefore = placed.Data.GetProperty("payBefore").GetDateTimeOffset();
        Assert.InRange(payBefore, before.AddMinutes(30).AddSeconds(-1), DateTimeOffset.UtcNow.AddMinutes(30));

        var started = await CheckoutAsync(customer, Id(placed.Data));
        Assert.Equal(HttpStatusCode.OK, started.Status);
        Assert.Equal(Id(placed.Data), started.Data.GetProperty("orderId").GetGuid());
        Assert.Equal("Pending", started.Data.GetProperty("status").GetString());
        Assert.Equal(260, started.Data.GetProperty("amount").GetDecimal());
        Assert.Equal("EGP", started.Data.GetProperty("currency").GetString());
        Assert.Equal(payBefore, started.Data.GetProperty("expiresAt").GetDateTimeOffset());
        Assert.StartsWith("http://localhost:4300/", UrlOf(started), StringComparison.Ordinal);

        var read = await GetAsync($"{Payments}/{Id(started.Data)}", customer.Token);
        Assert.Equal(started.Data.GetRawText(), read.Data.GetRawText());
    }

    [Fact]
    public async Task Clicking_often_starts_one_payment()
    {
        var customer = await NewCustomerAsync();
        var orderId = await PlaceOnlineAsync(customer);

        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => CheckoutAsync(customer, orderId)));

        Assert.All(results, result => Assert.Equal(HttpStatusCode.OK, result.Status));
        Assert.Single(results.Select(result => Id(result.Data)).Distinct());
        Assert.Single(results.Select(UrlOf).Distinct());
        await WithDatabaseAsync(async db =>
            Assert.Equal(1, await db.Payments.CountAsync(payment => payment.OrderId == orderId, Cancellation)));
    }

    [Fact]
    public async Task Failed_provider_can_be_asked_again_for_the_same_payment()
    {
        var gateway = new TestGateway { IsDown = true };
        await using var app = WithGateway(gateway);
        var customer = await NewCustomerAsync();
        var orderId = await PlaceOnlineAsync(customer);

        AssertError(
            await CheckoutAsync(customer, orderId, app),
            HttpStatusCode.ServiceUnavailable,
            "payment_provider_unavailable");
        gateway.IsDown = false;
        var started = await CheckoutAsync(customer, orderId, app);
        await CheckoutAsync(customer, orderId, app);

        Assert.Equal(HttpStatusCode.OK, started.Status);
        // Asked twice, not three times: a session that exists is used again.
        Assert.Equal(2, gateway.Requests.Count);
        Assert.Single(gateway.Requests.Select(request => request.Reference).Distinct());
        var request = gateway.Requests.Last();
        Assert.Equal((160, "EGP", "Sara Ali"), (request.Amount, request.Currency, request.Customer.FullName));
        Assert.Equal($"http://localhost:4300/checkout/payment/{orderId}", request.ReturnUrl);
    }

    [Fact]
    public async Task Only_a_waiting_online_order_can_be_paid()
    {
        var customer = await NewCustomerAsync();
        await AddToCartAsync(customer, await AddForSaleAsync(stock: 5));
        var cash = await PlaceAsync(customer, 160);
        Assert.Equal(JsonValueKind.Null, cash.Data.GetProperty("payBefore").ValueKind);
        Assert.Equal(JsonValueKind.Null, cash.Data.GetProperty("onlinePayment").ValueKind);
        AssertError(await CheckoutAsync(customer, Id(cash.Data)), HttpStatusCode.Conflict, "order_not_payable");

        var orderId = await PlaceOnlineAsync(customer);
        var started = await CheckoutAsync(customer, orderId);
        var cancelled = await SendToAsync(HttpMethod.Post, $"{Orders}/{orderId}/cancel", customer.Token, new { });
        Assert.Equal(JsonValueKind.Null, cancelled.Data.GetProperty("payBefore").ValueKind);
        AssertError(await CheckoutAsync(customer, orderId), HttpStatusCode.Conflict, "order_not_payable");
        Assert.Null(UrlOf(await GetAsync($"{Payments}/{Id(started.Data)}", customer.Token)));
    }

    [Fact]
    public async Task Late_customer_can_not_pay()
    {
        var customer = await NewCustomerAsync();
        var orderId = await PlaceOnlineAsync(customer);
        await WithDatabaseAsync(db => db.Orders
            .Where(order => order.Id == orderId)
            .ExecuteUpdateAsync(
                set => set.SetProperty(order => order.ReservationExpiresAt, DateTimeOffset.UtcNow.AddSeconds(-1)),
                Cancellation));

        AssertError(await CheckoutAsync(customer, orderId), HttpStatusCode.Conflict, "payment_time_over");
    }

    [Fact]
    public async Task Payments_belong_to_their_customer()
    {
        var customer = await NewCustomerAsync();
        var other = await NewCustomerAsync();
        var orderId = await PlaceOnlineAsync(customer);
        var started = await CheckoutAsync(customer, orderId);

        AssertError(await CheckoutAsync(other, orderId), HttpStatusCode.NotFound, "order_not_found");
        AssertError(
            await GetAsync($"{Payments}/{Id(started.Data)}", other.Token), HttpStatusCode.NotFound, "payment_not_found");
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await SendToAsync(HttpMethod.Post, $"{Payments}/checkout", null, new { orderId })).Status);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await SendToAsync(HttpMethod.Post, $"{Payments}/checkout", customer.Token, new { })).Status);
    }

    [Fact]
    public async Task Store_without_a_provider_only_takes_cash()
    {
        await using var app = Factory.WithWebHostBuilder(builder => builder.UseSetting("Payments:Provider", ""));
        var customer = await NewCustomerAsync();
        await AddToCartAsync(customer, await AddForSaleAsync(stock: 5));

        var preview = new HttpRequestMessage(HttpMethod.Get, $"{Orders}/preview?addressId={customer.AddressId}");
        preview.Headers.Authorization = new AuthenticationHeaderValue("Bearer", customer.Token);
        Assert.Equal(["CashOnDelivery"], MethodsOf(await SendAsync(preview, app)));

        var order = new HttpRequestMessage(HttpMethod.Post, Orders)
        {
            Content = JsonContent.Create(
                new { addressId = customer.AddressId, paymentMethod = "Online", expectedTotal = 160 })
        };
        order.Headers.Authorization = new AuthenticationHeaderValue("Bearer", customer.Token);
        order.Headers.Add("Idempotency-Key", $"{Guid.NewGuid()}");
        AssertError(
            await SendAsync(order, app), HttpStatusCode.UnprocessableEntity, "payment_method_unavailable");
        Assert.Equal(1, await CountInCartAsync(customer));
    }

    [Fact]
    public async Task Free_order_is_not_paid_online()
    {
        await ResetStoreAsync(shippingPrice: 0);
        var customer = await NewCustomerAsync();
        await AddToCartAsync(customer, await AddForSaleAsync(stock: 5));
        var code = $"FREE{Guid.NewGuid():N}"[..16].ToUpperInvariant();
        var coupon = await SendToAsync(
            HttpMethod.Post, "/api/v1/admin/coupons", Token, new { code, discountType = "Percentage", discountValue = 100 });
        Assert.Equal(HttpStatusCode.Created, coupon.Status);
        Assert.Equal(
            HttpStatusCode.OK, (await SendToAsync(HttpMethod.Put, $"{Cart}/coupon", customer.Token, new { code })).Status);

        Assert.Equal(["CashOnDelivery"], MethodsOf(await PreviewAsync(customer)));
        AssertError(
            await PlaceAsync(customer, 0, paymentMethod: "Online"), HttpStatusCode.UnprocessableEntity, "nothing_to_pay");
        Assert.Equal(HttpStatusCode.Created, (await PlaceAsync(customer, 0)).Status);
    }

    [Theory]
    [InlineData("Production", "Fake")]
    [InlineData("Development", "Unknown")]
    public async Task Wrong_provider_stops_the_start(string environment, string provider)
    {
        await using var app = Factory.WithWebHostBuilder(builder => builder
            .UseEnvironment(environment)
            .UseSetting("Payments:Provider", provider));

        Assert.Throws<OptionsValidationException>(() => app.CreateClient());
    }

    [Theory]
    [InlineData("true", "Paid", "Confirmed")]
    [InlineData("false", "Failed", "Pending")]
    public async Task Fake_page_reports_what_was_chosen(string succeeds, string payment, string order)
    {
        var customer = await NewCustomerAsync();
        var orderId = await PlaceOnlineAsync(customer);
        var started = await CheckoutAsync(customer, orderId);
        var page = new Uri(new Uri(UrlOf(started)!).AbsolutePath, UriKind.Relative);
        using var browser = Factory.CreateClient(
            new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var shown = await browser.GetAsync(page, Cancellation);
        Assert.Equal("text/html", shown.Content.Headers.ContentType?.MediaType);
        Assert.Contains("160.00 EGP", await shown.Content.ReadAsStringAsync(Cancellation), StringComparison.Ordinal);

        using var form = new FormUrlEncodedContent([new("succeeds", succeeds)]);
        using var answer = await browser.PostAsync(page, form, Cancellation);
        Assert.Equal(HttpStatusCode.SeeOther, answer.StatusCode);
        Assert.Equal($"http://localhost:4300/checkout/payment/{orderId}", answer.Headers.Location?.ToString());

        var read = await GetAsync($"{Payments}/{Id(started.Data)}", customer.Token);
        Assert.Equal(payment, read.Data.GetProperty("status").GetString());
        Assert.Null(UrlOf(read));
        var paidFor = (await GetAsync($"{Orders}/{orderId}", customer.Token)).Data;
        Assert.Equal(order, paidFor.GetProperty("status").GetString());
        Assert.Equal(payment, paidFor.GetProperty("onlinePayment").GetString());

        // Trying again replaces a refusal, but nothing replaces money.
        await CheckoutAsync(customer, orderId);
        Assert.Equal(
            payment == "Paid" ? "Paid" : "Pending",
            (await GetAsync($"{Orders}/{orderId}", customer.Token)).Data.GetProperty("onlinePayment").GetString());
    }

    [Fact]
    public async Task Fake_page_only_exists_with_the_fake_provider()
    {
        var customer = await NewCustomerAsync();
        var started = await CheckoutAsync(customer, await PlaceOnlineAsync(customer));
        var path = new Uri(UrlOf(started)!).AbsolutePath;
        await using var app = WithGateway(new TestGateway());

        AssertError(
            await SendAsync(new HttpRequestMessage(HttpMethod.Get, path), app),
            HttpStatusCode.NotFound,
            "payment_not_found");
        AssertError(await GetAsync($"{path}0", null), HttpStatusCode.NotFound, "payment_not_found");
    }

    private async Task<Guid> PlaceOnlineAsync(Customer customer)
    {
        await AddToCartAsync(customer, await AddForSaleAsync(stock: 5));
        var placed = await PlaceAsync(customer, 160, paymentMethod: "Online");
        Assert.Equal(HttpStatusCode.Created, placed.Status);
        return Id(placed.Data);
    }

    private Task<AuthResult> CheckoutAsync(
        Customer customer, Guid orderId, WebApplicationFactory<Program>? app = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"{Payments}/checkout")
        {
            Content = JsonContent.Create(new { orderId })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", customer.Token);
        return SendAsync(request, app ?? Factory);
    }

    private WebApplicationFactory<Program> WithGateway(TestGateway gateway) =>
        Factory.WithWebHostBuilder(builder => builder
            .UseSetting("Payments:Provider", gateway.Name)
            .ConfigureTestServices(services => services.AddSingleton<IPaymentGateway>(gateway)));

    private static string? UrlOf(AuthResult payment) => payment.Data.GetProperty("checkoutUrl").GetString();

    private static IEnumerable<string?> MethodsOf(AuthResult preview) =>
        preview.Data.GetProperty("paymentMethods").EnumerateArray().Select(method => method.GetString());
}
