namespace NexaCart.Domain.Shipping;

/// <summary>One of Egypt's governorates. The list is fixed, and shipping prices are set per governorate.</summary>
public sealed class Governorate
{
    public const int NameMaxLength = 50;

    public int Id { get; init; }
    public required string NameEn { get; init; }
    public required string NameAr { get; init; }
}
