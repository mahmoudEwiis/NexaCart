using System.Text.Json.Serialization;
using FluentValidation;
using NexaCart.Application.Carts;
using NexaCart.Application.Catalog;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Images;
using NexaCart.Application.Payments;
using NexaCart.Domain.Orders;
using NexaCart.Domain.Payments;

namespace NexaCart.Application.Orders;

public static class OrderRules
{
    public const int NoteMaxLength = 500;
    public const int CarrierNameMaxLength = 100;
    public const int TrackingNumberMaxLength = 100;
    public const int SearchMaxLength = 100;

    /// <summary>Fits the names and values of all the attributes, with what separates them.</summary>
    public const int VariantDescriptionMaxLength =
        ProductRules.MaxAttributes * (ProductRules.AttributeNameMaxLength + ProductRules.AttributeValueMaxLength + 4);
}

/// <summary>Orders everything in the customer's cart.</summary>
/// <param name="AddressId">One of the customer's saved addresses.</param>
/// <param name="PaymentMethod">How the customer wants to pay.</param>
/// <param name="ExpectedTotal">The grand total that the customer saw. It decides nothing: when it isn't the total any more, the order is refused, so nobody pays a price they didn't see.</param>
public sealed record PlaceOrderRequest(
    [property: JsonRequired] Guid AddressId,
    [property: JsonRequired] PaymentMethod PaymentMethod,
    [property: JsonRequired] decimal ExpectedTotal);

public sealed class PlaceOrderRequestValidator : AbstractValidator<PlaceOrderRequest>
{
    public PlaceOrderRequestValidator() => RuleFor(request => request.PaymentMethod).IsInEnum();
}

/// <param name="Reason">Optional. Only employees see it.</param>
public sealed record CancelOrderRequest(string? Reason = null);

public sealed class CancelOrderRequestValidator : AbstractValidator<CancelOrderRequest>
{
    public CancelOrderRequestValidator() =>
        RuleFor(request => request.Reason).MaximumLength(OrderRules.NoteMaxLength);
}

/// <summary>What the customer would order now, and what it would cost.</summary>
/// <param name="Cart">With today's prices.</param>
/// <param name="Price">Null when something in the cart can't be ordered as it is.</param>
/// <param name="PaymentMethods">How it can be paid.</param>
public sealed record OrderPreviewResponse(
    CartResponse Cart, OrderPrice? Price, IReadOnlyList<PaymentMethod> PaymentMethods);

/// <summary>Newest first.</summary>
public sealed record MyOrdersQuery : PageRequest;

public sealed class MyOrdersQueryValidator : PageRequestValidator<MyOrdersQuery>;

/// <summary>An order in a list. ItemCount is the sum of the quantities.</summary>
public sealed record OrderSummary(
    Guid Id,
    string Number,
    OrderStatus Status,
    PaymentMethod PaymentMethod,
    int ItemCount,
    decimal GrandTotal,
    DateTimeOffset CreatedAt);

/// <summary>
/// The names and prices are those of the moment of the order. Slug and Image belong to the product of today: Slug is
/// null when customers can't open it any more. LineTotal is without the discount. ReturnableQuantity is how many pieces the
/// customer can return now.
/// </summary>
public sealed record OrderItemResponse(
    Guid Id,
    Guid VariantId,
    string Sku,
    string ProductName,
    string? ProductNameAr,
    string? VariantDescription,
    string? VariantDescriptionAr,
    string? Slug,
    ImageResponse? Image,
    decimal UnitPrice,
    int Quantity,
    decimal DiscountAmount,
    decimal LineTotal,
    int ReturnableQuantity);

public sealed record OrderAddressResponse(
    string RecipientName,
    string PhoneNumber,
    string GovernorateName,
    string GovernorateNameAr,
    string City,
    string Street,
    string BuildingNumber,
    string? AdditionalDetails);

/// <summary>TrackingNumber is null when the carrier doesn't use one.</summary>
public sealed record ShipmentResponse(string CarrierName, string? TrackingNumber);

public sealed record OrderStepResponse(OrderStatus Status, DateTimeOffset CreatedAt);

/// <summary>
/// TaxTotal is already in the grand total. History starts with the oldest step. Shipment is null until the order is
/// shipped, and CanCancel says whether the customer can still cancel it. PayBefore is only there while the order waits for
/// an online payment, and ReturnBefore while something can be returned. OnlinePayment says how the latest attempt to pay
/// went, and is null when there was none. Refunds starts with the oldest.
/// </summary>
public sealed record OrderResponse(
    Guid Id,
    string Number,
    OrderStatus Status,
    PaymentMethod PaymentMethod,
    IReadOnlyList<OrderItemResponse> Items,
    OrderAddressResponse Address,
    string? CouponCode,
    decimal Subtotal,
    decimal DiscountTotal,
    decimal ShippingFee,
    decimal TaxTotal,
    decimal GrandTotal,
    DateTimeOffset CreatedAt,
    IReadOnlyList<OrderStepResponse> History,
    ShipmentResponse? Shipment,
    bool CanCancel,
    DateTimeOffset? PayBefore,
    PaymentStatus? OnlinePayment,
    DateTimeOffset? ReturnBefore,
    IReadOnlyList<OrderRefundResponse> Refunds);

/// <summary>IsNew is false when an earlier attempt had already placed the order.</summary>
public sealed record PlacedOrder(OrderResponse Order, bool IsNew);
