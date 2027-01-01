using FluentValidation;
using NexaCart.Application.Catalog;
using NexaCart.Application.Common.Models;
using NexaCart.Domain.Coupons;

namespace NexaCart.Application.Coupons;

public static class CouponRules
{
    /// <summary>Shorter codes are too easy to guess.</summary>
    public const int CodeMinLength = 3;

    public const int CodeMaxLength = 30;
    public const string CodePattern = @"^[A-Za-z0-9]+([-_][A-Za-z0-9]+)*\z";
    public const int MaxUsageLimit = 1_000_000;
    public const int MaxProducts = 100;
    public const int MaxCategories = 50;
}

/// <summary>Saving replaces all of it.</summary>
/// <param name="Code">Upper and lower case are the same.</param>
/// <param name="DiscountType">What the coupon does.</param>
/// <param name="DiscountValue">In percent or in pounds. Has to be left out for free shipping.</param>
/// <param name="MinimumOrderAmount">What all the products have to cost together, without the delivery.</param>
/// <param name="MaximumDiscountAmount">Only for percentages.</param>
/// <param name="StartsAt">Works right away without it.</param>
/// <param name="EndsAt">The first moment it no longer works. Never ends without it.</param>
/// <param name="TotalUsageLimit">For all customers together.</param>
/// <param name="PerCustomerUsageLimit">For each customer.</param>
/// <param name="ProductIds">For every product when this and the categories are empty.</param>
/// <param name="CategoryIds">Each also stands for everything below it.</param>
/// <param name="IsActive">False turns it off, whatever the dates say.</param>
public sealed record CouponRequest(
    string Code,
    CouponDiscountType? DiscountType,
    decimal? DiscountValue = null,
    decimal? MinimumOrderAmount = null,
    decimal? MaximumDiscountAmount = null,
    DateTimeOffset? StartsAt = null,
    DateTimeOffset? EndsAt = null,
    int? TotalUsageLimit = null,
    int? PerCustomerUsageLimit = null,
    IReadOnlyList<Guid>? ProductIds = null,
    IReadOnlyList<Guid>? CategoryIds = null,
    bool IsActive = true);

public sealed class CouponRequestValidator : AbstractValidator<CouponRequest>
{
    private const decimal MaxPercentage = 100;

    public CouponRequestValidator()
    {
        RuleFor(request => request.Code).Cascade(CascadeMode.Stop)
            .NotEmpty()
            .Length(CouponRules.CodeMinLength, CouponRules.CodeMaxLength)
            .Matches(CouponRules.CodePattern)
            .WithErrorCode("coupon_code")
            .WithMessage("Use English letters and digits, separated by single hyphens or underscores.");
        RuleFor(request => request.DiscountType).NotNull().IsInEnum();

        RuleFor(request => request.DiscountValue)
            .Null().When(request => request.DiscountType is CouponDiscountType.FreeShipping);
        RuleFor(request => request.DiscountValue)
            .NotNull().When(request => request.DiscountType is not CouponDiscountType.FreeShipping);
        RuleFor(request => request.DiscountValue)
            .GreaterThan(0).LessThanOrEqualTo(MaxPercentage).PrecisionScale(18, 2, true)
            .When(request => request.DiscountType is CouponDiscountType.Percentage);
        RuleFor(request => request.DiscountValue)
            .GreaterThan(0).LessThanOrEqualTo(ProductRules.MaxPrice).PrecisionScale(18, 2, true)
            .When(request => request.DiscountType is CouponDiscountType.FixedAmount);

        RuleFor(request => request.MinimumOrderAmount)
            .GreaterThan(0).LessThanOrEqualTo(ProductRules.MaxPrice).PrecisionScale(18, 2, true);
        RuleFor(request => request.MaximumDiscountAmount)
            .GreaterThan(0).LessThanOrEqualTo(ProductRules.MaxPrice).PrecisionScale(18, 2, true);
        RuleFor(request => request.MaximumDiscountAmount)
            .Null().When(request => request.DiscountType is not CouponDiscountType.Percentage);

        RuleFor(request => request.EndsAt)
            .GreaterThan(request => request.StartsAt).When(request => request.StartsAt is not null);
        RuleFor(request => request.TotalUsageLimit).InclusiveBetween(1, CouponRules.MaxUsageLimit);
        RuleFor(request => request.PerCustomerUsageLimit).InclusiveBetween(1, CouponRules.MaxUsageLimit);
        RuleFor(request => request.PerCustomerUsageLimit)
            .LessThanOrEqualTo(request => request.TotalUsageLimit)
            .When(request => request.TotalUsageLimit is not null);

        RuleFor(request => request.ProductIds)
            .Must(ids => ids!.Count <= CouponRules.MaxProducts)
            .WithErrorCode("too_many")
            .WithMessage($"Choose up to {CouponRules.MaxProducts} products.")
            .When(request => request.ProductIds is not null);
        RuleFor(request => request.CategoryIds)
            .Must(ids => ids!.Count <= CouponRules.MaxCategories)
            .WithErrorCode("too_many")
            .WithMessage($"Choose up to {CouponRules.MaxCategories} categories.")
            .When(request => request.CategoryIds is not null);
    }
}

public sealed record CouponStatusRequest(bool? IsActive);

public sealed class CouponStatusRequestValidator : AbstractValidator<CouponStatusRequest>
{
    public CouponStatusRequestValidator() => RuleFor(request => request.IsActive).NotNull();
}

/// <summary>The latest first.</summary>
public sealed record CouponUsagesQuery : PageRequest;

public sealed class CouponUsagesQueryValidator : PageRequestValidator<CouponUsagesQuery>;

/// <summary>An order that has a coupon. The discount is zero for free shipping.</summary>
public sealed record CouponUsageResponse(
    Guid OrderId,
    string OrderNumber,
    string CustomerName,
    decimal DiscountAmount,
    decimal GrandTotal,
    DateTimeOffset UsedAt);

/// <summary>Newest first.</summary>
public sealed record CouponsQuery : PageRequest
{
    /// <summary>A part of the code.</summary>
    public string? Search { get; init; }

    public CouponState? State { get; init; }
}

public sealed class CouponsQueryValidator : PageRequestValidator<CouponsQuery>
{
    public CouponsQueryValidator()
    {
        RuleFor(query => query.Search).MaximumLength(CouponRules.CodeMaxLength);
        RuleFor(query => query.State).IsInEnum();
    }
}

/// <param name="Search">A part of the code.</param>
public sealed record CouponCountsQuery(string? Search = null);

public sealed class CouponCountsQueryValidator : AbstractValidator<CouponCountsQuery>
{
    public CouponCountsQueryValidator() =>
        RuleFor(query => query.Search).MaximumLength(CouponRules.CodeMaxLength);
}

/// <summary>A coupon in the list. It is restricted when it is only for some products or categories.</summary>
public sealed record CouponSummary(
    Guid Id,
    string Code,
    CouponState State,
    CouponDiscountType DiscountType,
    decimal? DiscountValue,
    decimal? MinimumOrderAmount,
    decimal? MaximumDiscountAmount,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    int? TotalUsageLimit,
    int? PerCustomerUsageLimit,
    int UsedCount,
    bool IsRestricted);

/// <summary>The state is the one of this moment. UsedCount is the number of orders that have the coupon.</summary>
public sealed record CouponResponse(
    Guid Id,
    string Code,
    CouponState State,
    CouponDiscountType DiscountType,
    decimal? DiscountValue,
    decimal? MinimumOrderAmount,
    decimal? MaximumDiscountAmount,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    int? TotalUsageLimit,
    int? PerCustomerUsageLimit,
    int UsedCount,
    bool IsActive,
    IReadOnlyList<CatalogLink> Products,
    IReadOnlyList<CatalogLink> Categories,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);
