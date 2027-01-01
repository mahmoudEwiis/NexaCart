using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using NexaCart.API.Authorization;
using NexaCart.Application.Common.Interfaces;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Payments;
using NexaCart.Application.Users;

namespace NexaCart.API.Controllers.Admin;

[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/admin/payments")]
public sealed class AdminPaymentsController(IRefundService refunds, ICurrentUser currentUser) : AdminControllerBase
{
    /// <summary>
    /// Gives back a payment, or a part of it. For cash, this records what an employee already gave back. The status of
    /// the refund says whether the provider did it, refused it or didn't answer yet.
    /// </summary>
    /// <param name="id">The payment.</param>
    /// <param name="idempotencyKey">A new GUID for every refund the employee wants, kept while the request is retried.</param>
    /// <param name="request">How much and why.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    [HttpPost("{id:guid}/refunds")]
    [HasPermission(Permissions.PaymentsRefund)]
    [ProducesResponseType<ApiResponse<RefundResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Refund(
        Guid id,
        [FromHeader(Name = "Idempotency-Key"), BindRequired] Guid idempotencyKey,
        RefundRequest request,
        CancellationToken cancellationToken) => Success(
        await refunds.CreateAsync(id, currentUser.Id, idempotencyKey, request, cancellationToken), "The refund");
}
