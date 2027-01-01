namespace NexaCart.Domain.Catalog;

/// <summary>A way in which variants differ, such as Color or Size. All products share the same list.</summary>
public sealed class AttributeDefinition
{
    public Guid Id { get; private set; }
    public required string Name { get; set; }
    public string? NameAr { get; set; }
}
