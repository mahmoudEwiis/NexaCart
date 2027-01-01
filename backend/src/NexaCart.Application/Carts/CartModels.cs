using FluentValidation;
using NexaCart.Application.Catalog;
using NexaCart.Application.Coupons;
using NexaCart.Application.Images;
using NexaCart.Domain.Coupons;

namespace NexaCart.Application.Carts;

public static class CartRules
{
    /// <summary>Of the same variant. Keeps one customer from buying everything.</summary>
    public const int MaxQuantity = 10;

    /// <summary>Different variants.</summary>
    public const int MaxItems = 50;
}

/// <summary>Whose cart it is: the customer's when there is a user id, otherwise the one that the token opens.</summary>
public sealed record CartOwner(Guid? UserId, string? GuestToken);

/// <summary>Adds to what the cart already has of the variant.</summary>
public sealed record AddCartItemRequest(Guid VariantId, int Quantity = 1);

public sealed class AddCartItemRequestValidator : AbstractValidator<AddCartItemRequest>
{
    public AddCartItemRequestValidator()
    {
        RuleFor(request => request.VariantId).NotEmpty();
        RuleFor(request => request.Quantity).InclusiveBetween(1, CartRules.MaxQuantity);
    }
}

/// <summary>Replaces the quantity.</summary>
public sealed record UpdateCartItemRequest(int Quantity);

public sealed class UpdateCartItemRequestValidator : AbstractValidator<UpdateCartItemRequest>
{
    public UpdateCartItemRequestValidator() =>
        RuleFor(request => request.Quantity).InclusiveBetween(1, CartRules.MaxQuantity);
}

/// <summary>Why an item can't be ordered as it is.</summary>
public enum CartItemProblem
{
    /// <summary>It isn't sold any more.</summary>
    Unavailable,
    OutOfStock,

    /// <summary>Something is left, but less than the quantity in the cart.</summary>
    NotEnoughStock
}

/// <summary>
/// The price is the one of this moment. MaxQuantity is the highest quantity that can be ordered now, and Problem is
/// null when the item can be ordered.
/// </summary>
public sealed record CartItemResponse(
    Guid Id,
    Guid VariantId,
    string Sku,
    CatalogLink Product,
    ImageResponse? Image,
    IReadOnlyList<VariantAttributeResponse> Attributes,
    decimal Price,
    decimal? CompareAtPrice,
    int Quantity,
    int MaxQuantity,
    decimal LineTotal,
    CartItemProblem? Problem);

/// <summary>Replaces the coupon that the cart had. Upper and lower case are the same.</summary>
public sealed record ApplyCouponRequest(string Code);

public sealed class ApplyCouponRequestValidator : AbstractValidator<ApplyCouponRequest>
{
    public ApplyCouponRequestValidator() =>
        RuleFor(request => request.Code).NotEmpty().MaximumLength(CouponRules.CodeMaxLength);
}

/// <summary>
/// The coupon of a cart. Problem says why it does nothing at the moment, and is null when it works. Only an order
/// uses it, so somebody else can still be faster.
/// </summary>
public sealed record CartCouponResponse(string Code, CouponProblem? Problem, decimal Discount, bool FreeShipping);

/// <summary>
/// ItemCount is the sum of the quantities. Subtotal leaves out what is unavailable or out of stock. The cart can be
/// ordered when it has items and none of them has a problem. The discount of the coupon isn't in the subtotal yet, and an
/// order isn't accepted while the coupon has a problem.
/// </summary>
public sealed record CartResponse(
    IReadOnlyList<CartItemResponse> Items,
    int ItemCount,
    decimal Subtotal,
    bool CanCheckout,
    CartCouponResponse? Coupon)
{
    /// <summary>What the subtotal and the coupon count.</summary>
    public static IReadOnlyList<CartItemResponse> Available(IReadOnlyList<CartItemResponse> items) =>
        [.. items.Where(item => item.Problem is not (CartItemProblem.Unavailable or CartItemProblem.OutOfStock))];

    public static CartResponse From(
        IReadOnlyList<CartItemResponse> items, CartCouponResponse? coupon = null) => new(
        items,
        items.Sum(item => item.Quantity),
        Available(items).Sum(item => item.LineTotal),
        items.Count > 0 && items.All(item => item.Problem is null),
        coupon);
}

/// <summary>What opens a guest's cart. Belongs in a cookie, not in the response.</summary>
public sealed record GuestToken(string Value, DateTimeOffset ExpiresAt);

/// <summary>The token is null for customers.</summary>
public sealed record SavedCart(CartResponse Cart, GuestToken? Token);

public enum CartMergeReason
{
    /// <summary>It isn't sold any more.</summary>
    Unavailable,
    OutOfStock,

    /// <summary>There are fewer left than the cart would have had.</summary>
    NotEnoughStock,

    /// <summary>Together it is more than a customer can buy.</summary>
    QuantityLimit,

    /// <summary>The customer's cart has too many different items already.</summary>
    CartFull
}

/// <summary>
/// An item, of the guest or of an earlier order, that isn't in the cart in full. Requested includes what the cart
/// already had, and Quantity is what it has now, which is zero when the item was left out.
/// </summary>
public sealed record CartMergeChange(
    Guid VariantId,
    string Sku,
    CatalogLink Product,
    IReadOnlyList<VariantAttributeResponse> Attributes,
    int Requested,
    int Quantity,
    CartMergeReason Reason);

public sealed record CartMergeResponse(CartResponse Cart, IReadOnlyList<CartMergeChange> Changes);
