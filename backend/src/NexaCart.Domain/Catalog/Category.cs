using NexaCart.Domain.Common;

namespace NexaCart.Domain.Catalog;

/// <summary>A group of products. Customers only see it while it and everything above it is active.</summary>
public sealed class Category : IAuditable
{
    public Guid Id { get; private set; }

    /// <summary>Null at the top level.</summary>
    public Guid? ParentId { get; set; }

    public required string Name { get; set; }
    public string? NameAr { get; set; }
    public required string Slug { get; set; }
    public string? Description { get; set; }
    public string? DescriptionAr { get; set; }

    /// <summary>Where the image is stored, without the address of the storage.</summary>
    public string? ImageKey { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>Lower numbers come first among the categories with the same parent.</summary>
    public int DisplayOrder { get; set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }
}
