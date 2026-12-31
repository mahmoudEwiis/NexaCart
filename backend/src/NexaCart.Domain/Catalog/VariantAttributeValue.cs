namespace NexaCart.Domain.Catalog;

/// <summary>What makes a variant different from the others, such as Color: Black.</summary>
public sealed class VariantAttributeValue
{
    public int VariantId { get; private set; }
    public required int AttributeId { get; init; }
    public required string Value { get; set; }
    public string? ValueAr { get; set; }
}
