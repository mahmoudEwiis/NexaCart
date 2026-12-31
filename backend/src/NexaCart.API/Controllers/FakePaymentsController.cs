using System.Globalization;
using System.Text.Encodings.Web;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexaCart.Application.Payments;
using NexaCart.Domain.Payments;

namespace NexaCart.API.Controllers;

/// <summary>
/// The page of the fake provider, for developers. It is outside of the web application, as that of a real one is.
/// </summary>
[ApiVersion(1.0)]
[AllowAnonymous]
[ApiExplorerSettings(IgnoreApi = true)]
[Route("api/v{version:apiVersion}/fake-payments/{reference}")]
public sealed class FakePaymentsController(IFakePayments payments) : ApiControllerBase
{
    [HttpGet]
    public async Task<ContentResult> Show(string reference, CancellationToken cancellationToken)
    {
        var payment = await payments.GetAsync(reference, cancellationToken);
        var amount = payment.Amount.ToString("N2", CultureInfo.InvariantCulture);
        // After a refusal, a real provider can still report a success. Paying here again tries that.
        var choices = payment.Status == PaymentStatus.Paid
            ? "<p>This payment is already paid.</p>"
            : """
              <form method="post">
                <button name="succeeds" value="true">Pay</button>
                <button name="succeeds" value="false">Decline</button>
              </form>
              """;

        Response.Headers.CacheControl = "no-store";
        return Content(
            $$"""
              <!DOCTYPE html>
              <html lang="en">
              <head>
                <meta charset="utf-8">
                <meta name="viewport" content="width=device-width">
                <title>Test payment</title>
                <style>
                  :root { color-scheme: light dark; font-family: system-ui, sans-serif; }
                  main { max-width: 24rem; margin: 4rem auto; padding: 0 1rem; }
                  button { font: inherit; min-height: 2.75rem; padding: 0 1.5rem; }
                </style>
              </head>
              <body>
                <main>
                  <h1>Test payment</h1>
                  <p>Order {{HtmlEncoder.Default.Encode(payment.OrderNumber)}}: <strong>{{amount}} {{HtmlEncoder.Default.Encode(payment.Currency)}}</strong></p>
                  <p>No money is taken. Choose what the payment provider reports.</p>
                  {{choices}}
                </main>
              </body>
              </html>
              """,
            "text/html; charset=utf-8");
    }

    [HttpPost]
    public async Task<IActionResult> Complete(
        string reference, [FromForm] bool succeeds, CancellationToken cancellationToken)
    {
        var next = await payments.CompleteAsync(reference, succeeds, cancellationToken);
        Response.Headers.Location = next;
        // Going back or refreshing doesn't send the form again.
        return StatusCode(StatusCodes.Status303SeeOther);
    }
}
