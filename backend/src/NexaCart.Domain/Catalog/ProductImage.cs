namespace NexaCart.Domain.Catalog;

public sealed class ProductImage
{
    public Guid Id { get; private set; }
    public required Guid ProductId { get; init; }

    /// <summary>Where the files are stored, without the address of the storage.</summary>
    public required string ImageKey { get; init; }

    /// <summary>The one shown in lists. A product with images always has exactly one.</summary>
    public bool IsPrimary { get; set; }

    public int DisplayOrder { get; set; }
}
