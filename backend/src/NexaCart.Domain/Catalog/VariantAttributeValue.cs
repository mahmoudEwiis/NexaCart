namespace NexaCart.Domain.Catalog;

/// <summary>What makes a variant different from the others, such as Color: Black.</summary>
public sealed class VariantAttributeValue
{
    public Guid VariantId { get; private set; }
    public required Guid AttributeId { get; init; }
    public required string Value { get; set; }
    public string? ValueAr { get; set; }
}
