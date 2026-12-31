using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NexaCart.Application.Payments;
using NexaCart.Domain.Payments;

namespace NexaCart.Infrastructure.Payments;

/// <summary>Cards and wallets in Egypt, on a page of Paymob. See https://developers.paymob.com.</summary>
internal sealed partial class PaymobGateway(
    IHttpClientFactory clients,
    IOptions<PaymobOptions> options,
    PaymentLinks links,
    TimeProvider clock,
    ILogger<PaymobGateway> logger) : IPaymentGateway
{
    public const string GatewayName = "Paymob";
    private const int MaxNameLength = 50;
    private const int MaxLoggedLength = 500;

    /// <summary>What Paymob signs of a transaction, in this order.</summary>
    private static readonly string[][] SignedFields =
    [
        ["amount_cents"], ["created_at"], ["currency"], ["error_occured"], ["has_parent_transaction"], ["id"],
        ["integration_id"], ["is_3d_secure"], ["is_auth"], ["is_capture"], ["is_refunded"], ["is_standalone_payment"],
        ["is_voided"], ["order", "id"], ["owner"], ["pending"], ["source_data", "pan"], ["source_data", "sub_type"],
        ["source_data", "type"], ["success"]
    ];

    /// <summary>Paymob's tokens work for an hour.</summary>
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromMinutes(45);

    private sealed record Token(string Value, DateTimeOffset ExpiresAt);

    private Token? _token;

    public string Name => GatewayName;

    public async Task<PaymentSession> CreateSessionAsync(
        PaymentSessionRequest request, CancellationToken cancellationToken)
    {
        var cents = ToCents(request.Amount);
        var names = request.Customer.FullName.Split(' ', 2, StringSplitOptions.TrimEntries);
        var body = new Dictionary<string, object?>
        {
            ["amount"] = cents,
            ["currency"] = request.Currency,
            ["payment_methods"] = options.Value.ReadIntegrationIds(),
            ["items"] = new[] { new { name = request.OrderNumber, amount = cents, quantity = 1 } },
            ["billing_data"] = new
            {
                first_name = Shorten(names[0]),
                last_name = Shorten(names[^1]),
                email = request.Customer.Email ?? "NA",
                phone_number = request.Customer.PhoneNumber,
                country = "EGY"
            },
            // Paymob takes a reference only once. If its answer got lost, the next attempt needs another one.
            ["special_reference"] = $"{request.Reference:N}-{RandomNumberGenerator.GetHexString(8, lowercase: true)}",
            ["expiration"] = Math.Max(1, (long)(request.ExpiresAt - clock.GetUtcNow()).TotalSeconds),
            ["redirection_url"] = request.ReturnUrl
        };
        // Paymob can't reach a development machine. The store asks for the result by itself there.
        if (links.Webhook(GatewayName) is { } webhook)
        {
            body["notification_url"] = webhook;
        }

        var (status, answer) = await SendAsync(
            HttpMethod.Post, "v1/intention/", body, new("Token", options.Value.SecretKey), cancellationToken);
        if (IsSuccess(status)
            && Text(answer, "intention_order_id") is { Length: > 0 } orderId
            && Text(answer, "client_secret") is { Length: > 0 } clientSecret)
        {
            return new PaymentSession(
                orderId,
                $"{BaseUrl}/unifiedcheckout/?publicKey={Uri.EscapeDataString(options.Value.PublicKey)}"
                    + $"&clientSecret={Uri.EscapeDataString(clientSecret)}");
        }

        LogRefused(logger, "a new payment", (int)status, Shorten(answer));
        throw PaymentErrors.ProviderUnavailable();
    }

    public PaymentNotification? ReadNotification(PaymentWebhook webhook)
    {
        JsonElement message;
        try
        {
            message = JsonSerializer.Deserialize<JsonElement>(webhook.Body.Span);
        }
        catch (JsonException)
        {
            throw PaymentErrors.InvalidSignature();
        }

        // Such as a saved card, which is signed in another way. The store doesn't use those.
        if (Text(message, "type") != "TRANSACTION")
        {
            return null;
        }

        var transaction = Find(message, "obj");
        var expected = Convert.ToHexStringLower(HMACSHA512.HashData(
            Encoding.UTF8.GetBytes(options.Value.HmacSecret),
            Encoding.UTF8.GetBytes(string.Concat(SignedFields.Select(path => Text(transaction, path))))));
        // Without a secret, anybody could sign.
        if (string.IsNullOrWhiteSpace(options.Value.HmacSecret)
            || !webhook.Query.TryGetValue("hmac", out var signature)
            || !CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(signature), Encoding.UTF8.GetBytes(expected)))
        {
            throw PaymentErrors.InvalidSignature();
        }

        return ReadTransaction(transaction);
    }

    public async Task<PaymentNotification?> FindAsync(string providerReference, CancellationToken cancellationToken)
    {
        var (status, transaction) = await InquireAsync(
            HttpMethod.Post,
            "api/ecommerce/orders/transaction_inquiry",
            new { order_id = providerReference },
            cancellationToken);
        if (IsSuccess(status))
        {
            return ReadTransaction(transaction);
        }

        // Nobody tried to pay yet.
        if (status == HttpStatusCode.NotFound)
        {
            return null;
        }

        LogRefused(logger, "a question about a payment", (int)status, Shorten(transaction));
        throw PaymentErrors.ProviderUnavailable();
    }

    public async Task<string> RefundAsync(PaymentRefundRequest request, CancellationToken cancellationToken)
    {
        var transactionId = long.Parse(request.TransactionReference!, CultureInfo.InvariantCulture);
        // Paymob doesn't know our reference, so it would refund twice. Before asking again, look what went back.
        if (request.Retry is { } retry && await WentBackAsync(transactionId, request.Amount, retry, cancellationToken))
        {
            return request.TransactionReference!;
        }

        var (status, answer) = await SendAsync(
            HttpMethod.Post,
            "api/acceptance/void_refund/refund",
            new { transaction_id = transactionId, amount_cents = ToCents(request.Amount) },
            new("Token", options.Value.SecretKey),
            cancellationToken);
        if (IsSuccess(status) && (IsTrue(answer, "success") || IsTrue(answer, "pending")))
        {
            return Text(answer, "id");
        }

        LogRefused(logger, "a refund", (int)status, Shorten(answer));
        // A wrong key or too many requests can be solved. Any other refusal stays one.
        throw (int)status is >= 500 or 401 or 408 or 429
            ? PaymentErrors.ProviderUnavailable()
            : PaymentErrors.RefundRefused();
    }

    /// <summary>Whether an earlier attempt worked, although its answer got lost.</summary>
    private async Task<bool> WentBackAsync(
        long transactionId, decimal amount, RefundRetry retry, CancellationToken cancellationToken)
    {
        var (status, transaction) = await InquireAsync(
            HttpMethod.Get, $"api/acceptance/transactions/{transactionId}", body: null, cancellationToken);
        if (!IsSuccess(status)
            || !long.TryParse(Text(transaction, "refunded_amount_cents"), CultureInfo.InvariantCulture, out var refunded))
        {
            LogRefused(logger, "a question about a refund", (int)status, Shorten(transaction));
            throw PaymentErrors.ProviderUnavailable();
        }

        var before = ToCents(retry.Refunded);
        if (refunded == before)
        {
            return false;
        }

        if (refunded == before + ToCents(amount) || refunded == before + ToCents(amount + retry.Waiting))
        {
            return true;
        }

        // Such as a refund that somebody made in Paymob's dashboard. Guessing could give the money back twice.
        LogUnclearRefund(logger, transactionId, refunded, before);
        throw PaymentErrors.ProviderUnavailable();
    }

    /// <summary>Returns null when it isn't a finished attempt to pay, such as a refund.</summary>
    private static PaymentNotification? ReadTransaction(JsonElement transaction)
    {
        if (!IsFalse(transaction, "pending")
            || !IsFalse(transaction, "has_parent_transaction")
            || !IsFalse(transaction, "is_auth")
            || !IsFalse(transaction, "is_voided")
            || !IsFalse(transaction, "is_refunded")
            || !long.TryParse(Text(transaction, "amount_cents"), CultureInfo.InvariantCulture, out var cents)
            || !Guid.TryParseExact(
                Text(transaction, "order", "merchant_order_id").Split('-')[0], "N", out var reference))
        {
            return null;
        }

        var id = Text(transaction, "id");
        var succeeded = IsTrue(transaction, "success");
        return new PaymentNotification(
            succeeded ? id : $"{id}-failed",
            reference,
            succeeded ? PaymentStatus.Paid : PaymentStatus.Failed,
            cents / 100m,
            Text(transaction, "currency"),
            id,
            // Our reference isn't signed, but this is.
            Text(transaction, "order", "id"));
    }

    /// <summary>Questions need a token, which Paymob gives for the API key.</summary>
    private async Task<(HttpStatusCode Status, JsonElement Answer)> InquireAsync(
        HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        var token = _token;
        if (token is null || token.ExpiresAt <= clock.GetUtcNow())
        {
            var (status, answer) = await SendAsync(
                HttpMethod.Post,
                "api/auth/tokens",
                new { api_key = options.Value.ApiKey },
                authorization: null,
                cancellationToken);
            if (!IsSuccess(status) || Text(answer, "token") is not { Length: > 0 } value)
            {
                // The answer isn't logged, because it could have the token in it.
                LogRefused(logger, "the API key", (int)status, "");
                throw PaymentErrors.ProviderUnavailable();
            }

            _token = token = new Token(value, clock.GetUtcNow() + TokenLifetime);
        }

        var result = await SendAsync(method, path, body, new("Bearer", token.Value), cancellationToken);
        if (result.Status == HttpStatusCode.Unauthorized)
        {
            _token = null;
        }

        return result;
    }

    private async Task<(HttpStatusCode Status, JsonElement Answer)> SendAsync(
        HttpMethod method,
        string path,
        object? body,
        AuthenticationHeaderValue? authorization,
        CancellationToken cancellationToken)
    {
        using var client = clients.CreateClient(GatewayName);
        using var request = new HttpRequestMessage(method, $"{BaseUrl}/{path}");
        request.Headers.Authorization = authorization;
        request.Content = body is null ? null : JsonContent.Create(body);
        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            var text = await response.Content.ReadAsStringAsync(cancellationToken);
            return (response.StatusCode, Parse(text));
        }
        catch (Exception exception) when (
            exception is HttpRequestException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw PaymentErrors.ProviderUnavailable(exception);
        }
    }

    private string BaseUrl => options.Value.BaseUrl.TrimEnd('/');

    /// <summary>An error page isn't JSON. It is kept as text, for the log.</summary>
    private static JsonElement Parse(string text)
    {
        try
        {
            return JsonSerializer.Deserialize<JsonElement>(text);
        }
        catch (JsonException)
        {
            return JsonSerializer.SerializeToElement(text);
        }
    }

    private static JsonElement Find(JsonElement element, params string[] path)
    {
        foreach (var name in path)
        {
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out element))
            {
                return default;
            }
        }

        return element;
    }

    /// <summary>As Paymob writes it, because the signature covers exactly that. Empty when it isn't there.</summary>
    private static string Text(JsonElement element, params string[] path)
    {
        var value = Find(element, path);
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString()!,
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => ""
        };
    }

    private static bool IsTrue(JsonElement element, string name) => Find(element, name).ValueKind == JsonValueKind.True;

    private static bool IsFalse(JsonElement element, string name) => Find(element, name).ValueKind == JsonValueKind.False;

    private static bool IsSuccess(HttpStatusCode status) => (int)status is >= 200 and < 300;

    private static long ToCents(decimal amount) => decimal.ToInt64(amount * 100);

    private static string Shorten(string name) => name.Length <= MaxNameLength ? name : name[..MaxNameLength];

    private static string Shorten(JsonElement answer)
    {
        var text = answer.ValueKind == JsonValueKind.Undefined ? "" : answer.GetRawText();
        return text.Length <= MaxLoggedLength ? text : text[..MaxLoggedLength];
    }

    [LoggerMessage(LogLevel.Error, "Paymob refused {What} with {Status}: {Answer}")]
    private static partial void LogRefused(ILogger logger, string what, int status, string answer);

    [LoggerMessage(LogLevel.Error,
        "Paymob gave back {Refunded} of transaction {TransactionId}, but the store knows of {Known}. Look at it there")]
    private static partial void LogUnclearRefund(ILogger logger, long transactionId, long refunded, long known);
}
