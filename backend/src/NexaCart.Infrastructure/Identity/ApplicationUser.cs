using Microsoft.AspNetCore.Identity;
using NexaCart.Application.Users;
using NexaCart.Domain.Common;

namespace NexaCart.Infrastructure.Identity;

public sealed class ApplicationUser : IdentityUser<Guid>, IAuditable
{
    public required string FullName { get; set; }

    /// <summary>One of <see cref="Languages"/>.</summary>
    public string Language { get; set; } = Languages.English;

    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }
}
