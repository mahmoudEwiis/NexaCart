using FluentValidation;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Payments;
using NexaCart.Domain.Orders;

namespace NexaCart.Application.Orders;

/// <summary>Newest first. Includes orders from FromDate up to, but not including, ToDate.</summary>
public sealed record AdminOrdersQuery : PageRequest
{
    /// <summary>A part of the order's number, or of the name, email or phone number of the customer or recipient.</summary>
    public string? Search { get; init; }

    /// <summary>Only the orders of one customer.</summary>
    public Guid? CustomerId { get; init; }

    public OrderStatus? Status { get; init; }

    public PaymentMethod? PaymentMethod { get; init; }

    /// <summary>Only delivered orders whose cash the store doesn't have yet.</summary>
    public bool CashDue { get; init; }

    /// <summary>
    /// Only orders whose payment has to go back, or that the customer refused although they were paid. For those, an
    /// employee decides how much.
    /// </summary>
    public bool RefundDue { get; init; }

    public DateTimeOffset? FromDate { get; init; }

    public DateTimeOffset? ToDate { get; init; }
}

public sealed class AdminOrdersQueryValidator : PageRequestValidator<AdminOrdersQuery>
{
    public AdminOrdersQueryValidator()
    {
        RuleFor(query => query.Search).MaximumLength(OrderRules.SearchMaxLength);
        RuleFor(query => query.Status).IsInEnum();
        RuleFor(query => query.PaymentMethod).IsInEnum();
        RuleFor(query => query.ToDate).GreaterThan(query => query.FromDate).When(query => query.FromDate is not null);
    }
}

/// <summary>The same filters as in the list. Only the payment method is left out where the list is only about cash.</summary>
public sealed record AdminOrderCountsQuery(
    string? Search = null,
    PaymentMethod? PaymentMethod = null,
    DateTimeOffset? FromDate = null,
    DateTimeOffset? ToDate = null);

public sealed class AdminOrderCountsQueryValidator : AbstractValidator<AdminOrderCountsQuery>
{
    public AdminOrderCountsQueryValidator()
    {
        RuleFor(query => query.Search).MaximumLength(OrderRules.SearchMaxLength);
        RuleFor(query => query.PaymentMethod).IsInEnum();
        RuleFor(query => query.ToDate).GreaterThan(query => query.FromDate).When(query => query.FromDate is not null);
    }
}

/// <summary>How many orders wait for each step.</summary>
/// <param name="ToConfirm">Without those that are paid online, which their payment confirms.</param>
/// <param name="ToPrepare">Confirmed.</param>
/// <param name="ToShip">Being prepared.</param>
/// <param name="OnTheWay">Shipped.</param>
/// <param name="CashDue">Delivered, and the store doesn't have the cash yet.</param>
/// <param name="RefundDue">The customer should get money back.</param>
public sealed record AdminOrderCounts(
    int ToConfirm, int ToPrepare, int ToShip, int OnTheWay, int CashDue, int RefundDue);

/// <summary>The tracking number is optional.</summary>
public sealed record ShipmentRequest(string CarrierName, string? TrackingNumber = null);

public sealed class ShipmentRequestValidator : AbstractValidator<ShipmentRequest>
{
    public ShipmentRequestValidator()
    {
        RuleFor(request => request.CarrierName).NotEmpty().MaximumLength(OrderRules.CarrierNameMaxLength);
        RuleFor(request => request.TrackingNumber).MaximumLength(OrderRules.TrackingNumberMaxLength);
    }
}

/// <param name="Status">Only what the order's lifecycle allows from where it is.</param>
/// <param name="Version">The version that the employee saw. The change is refused when the order changed since.</param>
/// <param name="Note">Why. Needed for Cancelled and Returned. Only employees see it.</param>
/// <param name="Shipment">Needed for Shipped, and only used there.</param>
public sealed record OrderStatusRequest(
    OrderStatus? Status, byte[] Version, string? Note = null, ShipmentRequest? Shipment = null);

public sealed class OrderStatusRequestValidator : AbstractValidator<OrderStatusRequest>
{
    public OrderStatusRequestValidator()
    {
        RuleFor(request => request.Status).NotNull().IsInEnum();
        RuleFor(request => request.Version).NotEmpty();
        RuleFor(request => request.Note).MaximumLength(OrderRules.NoteMaxLength);
        RuleFor(request => request.Note).NotEmpty()
            .When(request => request.Status is OrderStatus.Cancelled or OrderStatus.Returned);
        RuleFor(request => request.Shipment).NotNull().When(request => request.Status is OrderStatus.Shipped);
        RuleFor(request => request.Shipment!).SetValidator(new ShipmentRequestValidator())
            .When(request => request.Shipment is not null);
    }
}

public sealed record UpdateShipmentRequest(ShipmentRequest Shipment, byte[] Version);

public sealed class UpdateShipmentRequestValidator : AbstractValidator<UpdateShipmentRequest>
{
    public UpdateShipmentRequestValidator()
    {
        RuleFor(request => request.Shipment).NotNull().SetValidator(new ShipmentRequestValidator());
        RuleFor(request => request.Version).NotEmpty();
    }
}

public sealed record CollectPaymentRequest(byte[] Version);

public sealed class CollectPaymentRequestValidator : AbstractValidator<CollectPaymentRequest>
{
    public CollectPaymentRequestValidator() => RuleFor(request => request.Version).NotEmpty();
}

/// <summary>
/// An order in the list of the employees, with what they need to move it on. ItemCount is the sum of the quantities.
/// PhoneNumber is the one of the customer, or of the recipient when the customer has none. NextStatuses,
/// CanCollectPayment and Version are the same as in the details.
/// </summary>
public sealed record AdminOrderSummary(
    Guid Id,
    string Number,
    OrderStatus Status,
    PaymentMethod PaymentMethod,
    bool IsPaid,
    Guid CustomerId,
    string CustomerName,
    string PhoneNumber,
    string GovernorateName,
    string GovernorateNameAr,
    int ItemCount,
    decimal GrandTotal,
    DateTimeOffset CreatedAt,
    ShipmentResponse? Shipment,
    IReadOnlyList<OrderStatus> NextStatuses,
    bool CanCollectPayment,
    byte[] Version);

/// <summary>The account that ordered. The recipient can be somebody else.</summary>
public sealed record OrderCustomerResponse(Guid Id, string FullName, string? Email, string? PhoneNumber);

/// <summary>UserName is null when the system did it.</summary>
public sealed record AdminOrderStepResponse(
    OrderStatus Status, string? Note, string? UserName, DateTimeOffset CreatedAt);

/// <param name="Order">What the customer sees.</param>
/// <param name="Customer">Who ordered it.</param>
/// <param name="Steps">The history with who did it and why, the oldest first.</param>
/// <param name="PaidAt">When the store got the money. Null while it hasn't.</param>
/// <param name="NextStatuses">What employees can change the status to.</param>
/// <param name="CanCollectPayment">Whether the cash of this order can be recorded now.</param>
/// <param name="Payments">Every attempt to pay it, and collected cash, the oldest first.</param>
/// <param name="Version">Send it back with every change.</param>
public sealed record AdminOrderResponse(
    OrderResponse Order,
    OrderCustomerResponse Customer,
    IReadOnlyList<AdminOrderStepResponse> Steps,
    DateTimeOffset? PaidAt,
    IReadOnlyList<OrderStatus> NextStatuses,
    bool CanCollectPayment,
    IReadOnlyList<AdminPaymentResponse> Payments,
    byte[] Version);
