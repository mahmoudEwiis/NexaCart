using NexaCart.Domain.Inventory;

namespace NexaCart.Domain.Catalog;

/// <summary>What customers buy, such as the black T-shirt in size M.</summary>
public sealed class ProductVariant
{
    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }

    /// <summary>The store's own code for the item, in capital letters. No two variants share one.</summary>
    public required string Sku { get; set; }

    /// <summary>In Egyptian pounds, tax included.</summary>
    public decimal Price { get; set; }

    /// <summary>The higher price it is shown to be reduced from. Null without a reduction.</summary>
    public decimal? CompareAtPrice { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>The place in the list the employee arranged, so sizes stay in the order S, M, L.</summary>
    public int DisplayOrder { get; set; }

    /// <summary>Every variant has one, starting empty. Null when it was not loaded.</summary>
    public InventoryItem? Stock { get; init; }

    public List<VariantAttributeValue> AttributeValues { get; } = [];
}
