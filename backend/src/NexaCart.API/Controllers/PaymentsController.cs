using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using NexaCart.Application.Common.Interfaces;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Payments;

namespace NexaCart.API.Controllers;

/// <summary>The online payments of the signed-in customer. The customer pays on a page of the payment provider.</summary>
[ApiVersion(1.0)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class PaymentsController(IPaymentService payments, ICurrentUser currentUser) : ApiControllerBase
{
    /// <summary>
    /// Returns the page where an order can be paid. Repeating the request returns the same page while that payment is
    /// pending.
    /// </summary>
    [HttpPost("checkout")]
    [ProducesResponseType<ApiResponse<PaymentResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Checkout(PaymentCheckoutRequest request, CancellationToken cancellationToken) =>
        Success(
            await payments.CheckoutAsync(currentUser.Id, request.OrderId, cancellationToken), "Where to pay the order");

    /// <summary>Returns one of the customer's payments.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<ApiResponse<PaymentResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Success(await payments.GetAsync(currentUser.Id, id, cancellationToken), "The payment");
}
