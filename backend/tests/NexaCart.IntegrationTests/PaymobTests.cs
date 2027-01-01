using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NexaCart.Application.Payments;
using NexaCart.Domain.Payments;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

/// <summary>Pays and refunds with Paymob, which <see cref="PaymobStub"/> plays. A piece costs 100, the delivery 60.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class PaymobTests : OrderTestBase
{
    private const string HmacSecret = "test-hmac-secret";
    private readonly PaymobStub _paymob = new();
    private readonly WebApplicationFactory<Program> _app;

    public PaymobTests(ApiFactory factory)
        : base(factory) =>
        _app = WithPaymob(factory);

    protected override ValueTask CleanUpAsync() => _app.DisposeAsync();

    private sealed record Started(Customer Customer, Guid OrderId, Guid PaymentId, string PaymobOrderId, string Reference);

    [Fact]
    public async Task Customer_pays_on_the_page_of_paymob()
    {
        var order = await StartAsync();

        var asked = Assert.Single(_paymob.CallsTo("/v1/intention/"));
        Assert.Equal("POST https://accept.paymob.com/v1/intention/", asked.Request);
        Assert.Equal("Token test-secret-key", asked.Authorization);
        Assert.Equal(16000, asked.Body.GetProperty("amount").GetInt64());
        Assert.Equal("EGP", asked.Body.GetProperty("currency").GetString());
        Assert.Equal([11L, 22L], asked.Body.GetProperty("payment_methods").EnumerateArray().Select(id => id.GetInt64()));
        Assert.Equal(16000, asked.Body.GetProperty("items")[0].GetProperty("amount").GetInt64());
        Assert.InRange(asked.Body.GetProperty("expiration").GetInt64(), 1, 30 * 60);
        Assert.Equal(
            $"https://store.example/checkout/payment/{order.OrderId}",
            asked.Body.GetProperty("redirection_url").GetString());
        Assert.Equal(
            "https://store.example/api/v1/payments/webhooks/Paymob",
            asked.Body.GetProperty("notification_url").GetString());
        foreach (var field in (string[])["first_name", "last_name", "email", "phone_number"])
        {
            Assert.NotEmpty(asked.Body.GetProperty("billing_data").GetProperty(field).GetString()!);
        }

        await WithDatabaseAsync(async db =>
        {
            var payment = await db.Payments.SingleAsync(payment => payment.Id == order.PaymentId, Cancellation);
            Assert.Equal(order.PaymobOrderId, payment.ProviderReference);
            Assert.Equal(
                "https://accept.paymob.com/unifiedcheckout/?publicKey=test-public-key&clientSecret=egy_csk_test",
                payment.CheckoutUrl);
        });

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(Transaction(order))).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(Transaction(order))).Status);

        await AssertPaymentAsync(order, PaymentStatus.Paid);
        await WithDatabaseAsync(async db =>
            Assert.Equal(1, await db.PaymentEvents.CountAsync(e => e.PaymentId == order.PaymentId, Cancellation)));
    }

    [Fact]
    public async Task Wrong_signature_changes_nothing()
    {
        var order = await StartAsync();
        var paid = Transaction(order);

        AssertError(await SendAsync(paid, signature: null), HttpStatusCode.Unauthorized, "invalid_signature");
        AssertError(await SendAsync(paid, signature: ""), HttpStatusCode.Unauthorized, "invalid_signature");
        AssertError(
            await SendAsync(paid, Sign(paid with { Success = false })), HttpStatusCode.Unauthorized, "invalid_signature");

        await AssertPaymentAsync(order, PaymentStatus.Pending);
    }

    [Fact]
    public async Task Signed_message_of_another_order_pays_nothing()
    {
        var paid = await StartAsync();
        var other = await StartAsync();

        // Our reference isn't signed, so a customer can put that of another order into a message that is.
        var forged = Transaction(paid) with { Reference = other.Reference };
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(forged)).Status);

        await AssertPaymentAsync(other, PaymentStatus.Pending);
        await AssertPaymentAsync(paid, PaymentStatus.Pending);
    }

    [Fact]
    public async Task Only_a_finished_payment_counts()
    {
        var order = await StartAsync();

        await SendAsync(Transaction(order) with { Pending = true, Success = false });
        await SendAsync(Transaction(order) with { HasParent = true });
        await AssertPaymentAsync(order, PaymentStatus.Pending);

        await SendAsync(Transaction(order) with { Success = false });
        await AssertPaymentAsync(order, PaymentStatus.Failed);

        // The customer tried another card on the same page.
        await SendAsync(Transaction(order) with { Id = NewId() });
        await AssertPaymentAsync(order, PaymentStatus.Paid);
    }

    [Fact]
    public async Task Store_asks_when_no_message_arrives()
    {
        var order = await StartAsync();
        await AskAsync();
        await AssertPaymentAsync(order, PaymentStatus.Pending);

        _paymob.Transactions[order.PaymobOrderId] = Body(Transaction(order) with { Success = false });
        await AskAsync();
        await AssertPaymentAsync(order, PaymentStatus.Failed);

        _paymob.Transactions[order.PaymobOrderId] = Body(Transaction(order) with { Id = NewId() });
        await AskAsync();
        await AssertPaymentAsync(order, PaymentStatus.Paid);

        // One token is enough for all questions.
        Assert.Single(_paymob.CallsTo("/api/auth/tokens"));
        Assert.All(
            _paymob.CallsTo("transaction_inquiry"), call => Assert.Equal("Bearer asked-token", call.Authorization));
    }

    [Fact]
    public async Task Money_goes_back_through_paymob()
    {
        var order = await PayAsync();

        Assert.Equal("Completed", await RefundAsync(order, 60.5m));

        var asked = Assert.Single(_paymob.CallsTo("void_refund/refund"));
        Assert.Equal("Token test-secret-key", asked.Authorization);
        Assert.Equal(6050, asked.Body.GetProperty("amount_cents").GetInt64());
        Assert.True(asked.Body.GetProperty("transaction_id").GetInt64() > 0);

        _paymob.RefundStatus = HttpStatusCode.BadRequest;
        Assert.Equal("Failed", await RefundAsync(order, 1));
        _paymob.RefundStatus = HttpStatusCode.BadGateway;
        Assert.Equal("Pending", await RefundAsync(order, 1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Refund_without_an_answer_never_goes_back_twice(bool arrived)
    {
        var order = await PayAsync();
        await RefundAsync(order, 10);
        _paymob.LosesRefundAnswers = arrived;
        _paymob.RefundStatus = arrived ? HttpStatusCode.OK : HttpStatusCode.BadGateway;
        Assert.Equal("Pending", await RefundAsync(order, 50));
        _paymob.LosesRefundAnswers = false;
        _paymob.RefundStatus = HttpStatusCode.OK;

        await RetryAsync(order);

        Assert.Equal(6000, _paymob.RefundedCents);
        Assert.Equal([RefundStatus.Completed, RefundStatus.Completed], await RefundsAsync(order));
    }

    [Fact]
    public async Task Refunds_that_the_store_does_not_know_of_wait_for_an_employee()
    {
        var order = await PayAsync();
        _paymob.RefundStatus = HttpStatusCode.BadGateway;
        await RefundAsync(order, 50);
        _paymob.RefundStatus = HttpStatusCode.OK;
        // Somebody used the dashboard of Paymob.
        _paymob.RefundedCents = 777;

        await RetryAsync(order);

        Assert.Equal(777, _paymob.RefundedCents);
        Assert.Equal([RefundStatus.Pending], await RefundsAsync(order));
    }

    [Theory]
    [InlineData("SecretKey", "")]
    [InlineData("HmacSecret", "")]
    [InlineData("IntegrationIds", "")]
    [InlineData("IntegrationIds", "card")]
    public async Task Api_does_not_start_with_half_an_account(string setting, string value)
    {
        await using var app = _app.WithWebHostBuilder(
            builder => builder.UseSetting($"Payments:Paymob:{setting}", value));

        var error = Assert.Throws<OptionsValidationException>(() => app.CreateClient());
        Assert.Contains("Payments:Paymob", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Nobody_can_sign_while_there_is_no_secret()
    {
        // Every store has the address, also when it uses another provider.
        var request = Message(Transaction(await StartAsync()), Sign(Transaction(await StartAsync()), secret: ""));

        AssertError(await SendAsync(request, Factory), HttpStatusCode.Unauthorized, "invalid_signature");
    }

    private WebApplicationFactory<Program> WithPaymob(ApiFactory factory) => factory.WithWebHostBuilder(builder => builder
        .UseSetting("Payments:Provider", "Paymob")
        .UseSetting("Payments:Paymob:ApiKey", "test-api-key")
        .UseSetting("Payments:Paymob:SecretKey", "test-secret-key")
        .UseSetting("Payments:Paymob:PublicKey", "test-public-key")
        .UseSetting("Payments:Paymob:HmacSecret", HmacSecret)
        .UseSetting("Payments:Paymob:IntegrationIds", "11, 22")
        .UseSetting("Email:WebBaseUrl", "https://store.example")
        .ConfigureTestServices(services => services
            .AddHttpClient("Paymob").ConfigurePrimaryHttpMessageHandler(() => _paymob)));

    private async Task<Started> StartAsync()
    {
        var variantId = await AddForSaleAsync(stock: 5);
        var customer = await NewCustomerAsync();
        await AddToCartAsync(customer, variantId);
        var placed = await PlaceAsync(customer, 160, paymentMethod: "Online");
        Assert.Equal(HttpStatusCode.Created, placed.Status);

        var checkout = Request(HttpMethod.Post, "/api/v1/payments/checkout", customer.Token, new { orderId = Id(placed.Data) });
        var started = await SendAsync(checkout, _app);
        Assert.Equal(HttpStatusCode.OK, started.Status);
        return new Started(
            customer,
            Id(placed.Data),
            Id(started.Data),
            _paymob.LastOrderId,
            _paymob.CallsTo("/v1/intention/")[^1].Body.GetProperty("special_reference").GetString()!);
    }

    private async Task<Started> PayAsync()
    {
        var order = await StartAsync();
        await SendAsync(Transaction(order));
        await AssertPaymentAsync(order, PaymentStatus.Paid);
        return order;
    }

    private async Task<string?> RefundAsync(Started order, decimal amount)
    {
        var request = Request(
            HttpMethod.Post,
            $"/api/v1/admin/payments/{order.PaymentId}/refunds",
            Token,
            new { amount, reason = "Test" });
        request.Headers.Add("Idempotency-Key", $"{Guid.NewGuid()}");
        return (await SendAsync(request, _app)).Data.GetProperty("status").GetString();
    }

    private async Task RetryAsync(Started order)
    {
        await WithDatabaseAsync(db => db.Refunds
            .Where(refund => refund.PaymentId == order.PaymentId)
            .ExecuteUpdateAsync(
                set => set.SetProperty(refund => refund.LastTriedAt, DateTimeOffset.UtcNow.AddMinutes(-3)),
                Cancellation));
        await using var scope = _app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IRefundService>().ProcessAsync(Cancellation);
    }

    private async Task AskAsync()
    {
        await using var scope = _app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IPaymentWebhooks>().AskAsync(Cancellation);
    }

    private async Task<List<RefundStatus>> RefundsAsync(Started order)
    {
        List<RefundStatus> found = [];
        await WithDatabaseAsync(async db => found = await db.Refunds
            .Where(refund => refund.PaymentId == order.PaymentId)
            .OrderBy(refund => refund.CreatedAt)
            .Select(refund => refund.Status)
            .ToListAsync(Cancellation));
        return found;
    }

    private Task AssertPaymentAsync(Started order, PaymentStatus status) => WithDatabaseAsync(async db =>
        Assert.Equal(
            status,
            (await db.Payments.SingleAsync(payment => payment.Id == order.PaymentId, Cancellation)).Status));

    private sealed record PaymobTransaction(
        long Id, string OrderId, string Reference, bool Success = true, bool Pending = false, bool HasParent = false);

    private static long NewId() => Random.Shared.NextInt64(1_000_000_000, 9_000_000_000);

    private readonly Dictionary<string, long> _transactionIds = [];

    /// <summary>The payment of the order. The same one every time.</summary>
    private PaymobTransaction Transaction(Started order)
    {
        if (!_transactionIds.TryGetValue(order.PaymobOrderId, out var id))
        {
            _transactionIds[order.PaymobOrderId] = id = NewId();
        }

        return new PaymobTransaction(id, order.PaymobOrderId, order.Reference);
    }

    private static object Body(PaymobTransaction transaction) => new
    {
        id = transaction.Id,
        pending = transaction.Pending,
        amount_cents = 16000,
        success = transaction.Success,
        is_auth = false,
        is_capture = false,
        is_standalone_payment = true,
        is_voided = false,
        is_refunded = false,
        is_3d_secure = true,
        integration_id = 11,
        has_parent_transaction = transaction.HasParent,
        order = new { id = long.Parse(transaction.OrderId, null), merchant_order_id = transaction.Reference },
        created_at = "2026-06-13T11:33:44.592345",
        currency = "EGP",
        error_occured = false,
        owner = 302852,
        source_data = new { pan = "2346", type = "card", sub_type = "MasterCard" }
    };

    /// <summary>Written out in the order of Paymob's documentation, and not with the code of the store.</summary>
    private static string Sign(PaymobTransaction transaction, string secret = HmacSecret)
    {
        static string Of(bool value) => value ? "true" : "false";
        var signed = $"160002026-06-13T11:33:44.592345EGPfalse{Of(transaction.HasParent)}{transaction.Id}11"
            + $"truefalsefalsefalsetruefalse{transaction.OrderId}302852{Of(transaction.Pending)}"
            + $"2346MasterCardcard{Of(transaction.Success)}";
        return Convert.ToHexStringLower(
            HMACSHA512.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(signed)));
    }

    private Task<AuthResult> SendAsync(PaymobTransaction transaction) => SendAsync(transaction, Sign(transaction));

    private Task<AuthResult> SendAsync(PaymobTransaction transaction, string? signature) =>
        SendAsync(Message(transaction, signature), _app);

    private static HttpRequestMessage Message(PaymobTransaction transaction, string? signature) => Request(
        HttpMethod.Post,
        $"/api/v1/payments/webhooks/paymob{(signature is null ? "" : $"?hmac={signature}")}",
        token: null,
        new { type = "TRANSACTION", obj = Body(transaction) });

    private static HttpRequestMessage Request(HttpMethod method, string url, string? token, object body)
    {
        var request = new HttpRequestMessage(method, url) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = token is null ? null : new AuthenticationHeaderValue("Bearer", token);
        return request;
    }
}
