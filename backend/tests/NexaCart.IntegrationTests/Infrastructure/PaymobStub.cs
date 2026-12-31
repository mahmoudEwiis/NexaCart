using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace NexaCart.IntegrationTests.Infrastructure;

internal sealed record PaymobCall(string Request, string? Authorization, JsonElement Body);

/// <summary>Answers like Paymob, as its documentation shows. No test talks to the real one.</summary>
internal sealed class PaymobStub : HttpMessageHandler
{
    private int _lastOrderId = Random.Shared.Next(100_000_000, 900_000_000);

    public ConcurrentQueue<PaymobCall> Calls { get; } = new();

    /// <summary>The last transaction of an order, by the id of the order.</summary>
    public ConcurrentDictionary<string, object> Transactions { get; } = new();

    public long RefundedCents { get; set; }

    /// <summary>The refund works, but the store doesn't hear of it.</summary>
    public bool LosesRefundAnswers { get; set; }

    public HttpStatusCode RefundStatus { get; set; } = HttpStatusCode.OK;

    public string LastOrderId => $"{_lastOrderId}";

    public IReadOnlyList<PaymobCall> CallsTo(string path) =>
        [.. Calls.Where(call => call.Request.Contains(path, StringComparison.Ordinal))];

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null
            ? default
            : await request.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        var call = new PaymobCall(
            $"{request.Method} {request.RequestUri}", request.Headers.Authorization?.ToString(), body);
        Calls.Enqueue(call);
        return request.RequestUri!.AbsolutePath switch
        {
            "/v1/intention/" => Json(
                new { intention_order_id = Interlocked.Increment(ref _lastOrderId), client_secret = "egy_csk_test" },
                HttpStatusCode.Created),
            "/api/auth/tokens" => Json(new { token = "asked-token" }, HttpStatusCode.Created),
            "/api/ecommerce/orders/transaction_inquiry" =>
                Transactions.TryGetValue(body.GetProperty("order_id").GetString()!, out var transaction)
                    ? Json(transaction)
                    : Json(new { detail = "Not found." }, HttpStatusCode.NotFound),
            "/api/acceptance/void_refund/refund" => Refund(body),
            _ => Json(new { refunded_amount_cents = RefundedCents })
        };
    }

    private HttpResponseMessage Refund(JsonElement body)
    {
        if (RefundStatus != HttpStatusCode.OK)
        {
            return Json(new { message = "Refused" }, RefundStatus);
        }

        RefundedCents += body.GetProperty("amount_cents").GetInt64();
        return LosesRefundAnswers
            ? throw new HttpRequestException("The connection was lost")
            : Json(new { id = 990, success = true, pending = false });
    }

    private static HttpResponseMessage Json(object body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = JsonContent.Create(body) };
}
