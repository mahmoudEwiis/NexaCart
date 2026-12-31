using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexaCart.Application.Payments;

namespace NexaCart.API.Controllers;

/// <summary>Where the payment providers report what happened. Only they can sign a message.</summary>
[ApiVersion(1.0)]
[AllowAnonymous]
[Route("api/v{version:apiVersion}/payments/webhooks")]
public sealed class PaymentWebhooksController(IPaymentWebhooks webhooks) : ApiControllerBase
{
    private const int MaxBytes = 64 * 1024;

    /// <summary>
    /// Takes a signed message of a provider. Sending the same one again changes nothing. Any other answer than 204
    /// means that it has to be sent again.
    /// </summary>
    [HttpPost("{provider}")]
    [RequestSizeLimit(MaxBytes)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Receive(string provider, CancellationToken cancellationToken)
    {
        using var body = new MemoryStream();
        await Request.Body.CopyToAsync(body, cancellationToken);
        await webhooks.ReceiveAsync(
            provider,
            new PaymentWebhook(
                body.ToArray(),
                Request.Headers.ToDictionary(
                    header => header.Key, header => header.Value.ToString(), StringComparer.OrdinalIgnoreCase),
                Request.Query.ToDictionary(
                    value => value.Key, value => value.Value.ToString(), StringComparer.OrdinalIgnoreCase)),
            cancellationToken);
        return NoContent();
    }
}
