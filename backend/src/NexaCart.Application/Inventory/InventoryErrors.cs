using NexaCart.Application.Common.Exceptions;
using NexaCart.Domain.Common;

namespace NexaCart.Application.Inventory;

public static class InventoryErrors
{
    public static NotFoundException VariantNotFound() => new("variant_not_found", "The variant was not found");

    // A request that refers to something unknown breaks a rule: the address itself was found.
    public static BusinessRuleException UnknownVariant() => new("variant_not_found", "The variant was not found");

    /// <param name="skus">The variants that don't have enough.</param>
    public static ConflictException InsufficientStock(IEnumerable<string> skus) =>
        new("insufficient_stock", $"Not enough in stock: {string.Join(", ", skus)}");

    /// <param name="skus">The variants whose stock changed before.</param>
    public static ConflictException VariantHasHistory(IEnumerable<string> skus) => new(
        "variant_has_history",
        $"These have stock movements, so deactivate them instead of deleting them: {string.Join(", ", skus)}");

    /// <summary>Only the database noticed it, so nobody knows which one.</summary>
    public static ConflictException VariantHasHistory(Exception innerException) => new(
        "variant_has_history",
        "A variant has stock movements, so deactivate it instead of deleting it",
        innerException);

    public static InvalidStateException StockNotReserved() =>
        new("stock_not_reserved", "No stock is reserved for the order");

    public static InvalidStateException StockAlreadyDeducted() =>
        new("stock_already_deducted", "The stock of the order has already left the store");

    public static InvalidStateException StockNotDeducted() =>
        new("stock_not_deducted", "The stock of the order never left the store");
}
