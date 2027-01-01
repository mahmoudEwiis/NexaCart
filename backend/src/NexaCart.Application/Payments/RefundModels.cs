using System.Text.Json.Serialization;
using FluentValidation;
using NexaCart.Domain.Payments;

namespace NexaCart.Application.Payments;

/// <param name="Amount">At most what is left of the payment.</param>
/// <param name="Reason">Only employees see it.</param>
/// <param name="ReturnRequestId">The return it belongs to, whose items the store must have. Null without one.</param>
public sealed record RefundRequest(
    [property: JsonRequired] decimal Amount, string Reason, Guid? ReturnRequestId = null);

public sealed class RefundRequestValidator : AbstractValidator<RefundRequest>
{
    public RefundRequestValidator()
    {
        RuleFor(request => request.Amount).GreaterThan(0).PrecisionScale(18, 2, ignoreTrailingZeros: true);
        RuleFor(request => request.Reason).NotEmpty().MaximumLength(PaymentRules.RefundReasonMaxLength);
    }
}

/// <param name="Id">Of the refund.</param>
/// <param name="ReturnRequestId">Null without a return.</param>
/// <param name="Amount">In the currency of the payment.</param>
/// <param name="Reason">Only for employees.</param>
/// <param name="Status">Failed means that the provider refused it, so it can be tried again as a new one.</param>
/// <param name="UserName">Null when the system did it.</param>
/// <param name="CreatedAt">When it was asked for.</param>
public sealed record RefundResponse(
    Guid Id,
    Guid? ReturnRequestId,
    decimal Amount,
    string Reason,
    RefundStatus Status,
    string? UserName,
    DateTimeOffset CreatedAt);

/// <summary>A payment of an order, for employees. Provider is Cash for collected cash.</summary>
/// <param name="Id">Of the payment.</param>
/// <param name="Provider">Who took it.</param>
/// <param name="Status">Stays Paid after a refund.</param>
/// <param name="Amount">What was asked for.</param>
/// <param name="Refundable">What can still go back. Zero when it didn't arrive.</param>
/// <param name="RefundDue">Whether all of it has to go back, because the order can't have it.</param>
/// <param name="PaidAt">Null when it didn't arrive.</param>
/// <param name="Refunds">The oldest first.</param>
public sealed record AdminPaymentResponse(
    Guid Id,
    string Provider,
    PaymentStatus Status,
    decimal Amount,
    decimal Refundable,
    bool RefundDue,
    DateTimeOffset? PaidAt,
    IReadOnlyList<RefundResponse> Refunds);

/// <summary>What the customer sees of a refund.</summary>
public sealed record OrderRefundResponse(decimal Amount, RefundStatus Status, DateTimeOffset CreatedAt);
