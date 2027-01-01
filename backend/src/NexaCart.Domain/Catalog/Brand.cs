using NexaCart.Domain.Common;

namespace NexaCart.Domain.Catalog;

public sealed class Brand : IAuditable
{
    public Guid Id { get; private set; }
    public required string Name { get; set; }
    public string? NameAr { get; set; }
    public required string Slug { get; set; }
    public string? Description { get; set; }
    public string? DescriptionAr { get; set; }

    /// <summary>Where the logo is stored, without the address of the storage.</summary>
    public string? LogoKey { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }
}
