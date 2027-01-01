using FluentValidation;
using NexaCart.Application.Catalog;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Images;
using NexaCart.Domain.Inventory;

namespace NexaCart.Application.Inventory;

public static class InventoryRules
{
    /// <summary>For one adjustment. Catches a price or a barcode typed in the wrong field.</summary>
    public const int MaxQuantity = 100_000;

    public const int ReasonMaxLength = 300;

    /// <summary>What employees can do by hand. The other types belong to orders.</summary>
    public static IReadOnlyList<InventoryTransactionType> AdjustmentTypes { get; } =
    [
        InventoryTransactionType.StockReceived,
        InventoryTransactionType.StockAdjustmentIncrease,
        InventoryTransactionType.StockAdjustmentDecrease
    ];

    /// <summary>How many days the activity of a product covers, with today.</summary>
    public const int ActivityDays = 30;
}

/// <summary>What a transaction did to the quantity on hand.</summary>
public enum StockChangeKind
{
    Added,
    Removed,

    /// <summary>Nothing: a piece was reserved for an order, or the reservation ended.</summary>
    Reserved
}

public static class StockChangeKinds
{
    public static IReadOnlyList<InventoryTransactionType> TypesOf(StockChangeKind kind) =>
        [.. Enum.GetValues<InventoryTransactionType>().Where(type => KindOf(type) == kind)];

    private static StockChangeKind KindOf(InventoryTransactionType type) => StockChange.Of(type, 1).OnHand switch
    {
        > 0 => StockChangeKind.Added,
        < 0 => StockChangeKind.Removed,
        _ => StockChangeKind.Reserved
    };
}

public enum StockStatus
{
    InStock,

    /// <summary>Something is left, but no more than the threshold.</summary>
    LowStock,

    /// <summary>Nothing can be sold. Some may still be on hand, reserved for orders.</summary>
    OutOfStock
}

public static class StockLevel
{
    /// <param name="available">What is on hand, but not reserved.</param>
    /// <param name="lowStockThreshold">Set by the employees for each variant.</param>
    public static StockStatus Of(int available, int lowStockThreshold) =>
        available <= 0 ? StockStatus.OutOfStock
        : available <= lowStockThreshold ? StockStatus.LowStock
        : StockStatus.InStock;

    /// <summary>A product is only low when none of its variants has enough.</summary>
    public static StockStatus OfProduct(int available, bool anyHasEnough) =>
        available <= 0 ? StockStatus.OutOfStock
        : anyHasEnough ? StockStatus.InStock
        : StockStatus.LowStock;
}

public sealed record InventoryQuery : PageRequest
{
    /// <summary>A part of the product's name, in either language, or of the SKU.</summary>
    public string? Search { get; init; }

    public Guid? ProductId { get; init; }

    public StockStatus? Status { get; init; }
}

public sealed class InventoryQueryValidator : PageRequestValidator<InventoryQuery>
{
    public InventoryQueryValidator()
    {
        RuleFor(query => query.Search).MaximumLength(ProductRules.NameMaxLength);
        RuleFor(query => query.Status).IsInEnum();
    }
}

public sealed record LowStockQuery : PageRequest;

public sealed class LowStockQueryValidator : PageRequestValidator<LowStockQuery>;

/// <summary>Includes transactions from FromDate up to, but not including, ToDate.</summary>
public sealed record InventoryTransactionQuery : PageRequest
{
    public Guid? VariantId { get; init; }

    public Guid? ProductId { get; init; }

    public InventoryTransactionType? Type { get; init; }

    public StockChangeKind? Kind { get; init; }

    public Guid? OrderId { get; init; }

    public DateTimeOffset? FromDate { get; init; }

    public DateTimeOffset? ToDate { get; init; }
}

public sealed class InventoryTransactionQueryValidator : PageRequestValidator<InventoryTransactionQuery>
{
    public InventoryTransactionQueryValidator()
    {
        RuleFor(query => query.Type).IsInEnum();
        RuleFor(query => query.Kind).IsInEnum();
        RuleFor(query => query.ToDate).GreaterThan(query => query.FromDate).When(query => query.FromDate is not null);
    }
}

/// <summary>The quantity is always positive. The reason is optional for received stock only.</summary>
public sealed record StockAdjustmentRequest(
    Guid VariantId, InventoryTransactionType? Type, int Quantity, string? Reason = null);

public sealed class StockAdjustmentRequestValidator : AbstractValidator<StockAdjustmentRequest>
{
    public StockAdjustmentRequestValidator()
    {
        RuleFor(request => request.VariantId).NotEmpty();
        RuleFor(request => request.Type).Cascade(CascadeMode.Stop)
            .NotNull()
            .Must(type => InventoryRules.AdjustmentTypes.Contains(type!.Value))
            .WithErrorCode("adjustment_type")
            .WithMessage($"Use one of: {string.Join(", ", InventoryRules.AdjustmentTypes)}.");
        RuleFor(request => request.Quantity).InclusiveBetween(1, InventoryRules.MaxQuantity);
        RuleFor(request => request.Reason).MaximumLength(InventoryRules.ReasonMaxLength);
        RuleFor(request => request.Reason).NotEmpty()
            .When(request => request.Type is not InventoryTransactionType.StockReceived);
    }
}

/// <summary>With zero, the variant is never low: it is either in stock or out of stock.</summary>
public sealed record LowStockThresholdRequest(int? Threshold);

public sealed class LowStockThresholdRequestValidator : AbstractValidator<LowStockThresholdRequest>
{
    public LowStockThresholdRequestValidator() =>
        RuleFor(request => request.Threshold).NotNull().InclusiveBetween(0, InventoryRules.MaxQuantity);
}

/// <summary>
/// Available is what can be sold: on hand, but not reserved. IsActive is false when the variant or its product isn't
/// sold any more, and UpdatedAt is when a quantity last changed.
/// </summary>
public sealed record InventoryItemResponse(
    Guid VariantId,
    string Sku,
    CatalogReference Product,
    ImageResponse? Image,
    IReadOnlyList<VariantAttributeResponse> Attributes,
    bool IsActive,
    int OnHand,
    int Reserved,
    int Available,
    int LowStockThreshold,
    StockStatus Status,
    DateTimeOffset? UpdatedAt);

/// <summary>What changed the stock of a product, from one day up to and including another, which is today.</summary>
public sealed record StockActivityResponse(DateOnly From, DateOnly To, IReadOnlyList<StockDayResponse> Changes);

/// <summary>
/// What was added to and removed from the quantity on hand of one variant on one day in Egypt. Shipped is the part of
/// what was removed that left with orders.
/// </summary>
public sealed record StockDayResponse(Guid VariantId, DateOnly Day, int Added, int Removed, int Shipped);

/// <summary>
/// The changes are negative when stock was taken away. The user is null when the system did it.
/// </summary>
public sealed record InventoryTransactionResponse(
    long Id,
    Guid VariantId,
    string Sku,
    CatalogReference Product,
    InventoryTransactionType Type,
    int Quantity,
    int OnHandChange,
    int ReservedChange,
    int OnHandAfter,
    int ReservedAfter,
    Guid? OrderId,
    string? OrderNumber,
    string? Reason,
    Guid? UserId,
    string? UserName,
    DateTimeOffset CreatedAt);
