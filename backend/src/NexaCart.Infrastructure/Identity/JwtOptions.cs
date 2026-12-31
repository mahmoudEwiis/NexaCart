using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace NexaCart.Infrastructure.Identity;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; init; } = "";

    [Required]
    public string Audience { get; init; } = "";

    /// <summary>Signs the access tokens. Comes from appsettings.Local.json or environment variables, never from the repository.</summary>
    [Required(ErrorMessage = "Jwt:Key is missing. The README shows how to create one for development.")]
    [MinLength(32)]
    public string Key { get; init; } = "";

    [Range(1, 60)]
    public int AccessTokenMinutes { get; init; } = 15;

    /// <summary>How long a device stays signed in without being used.</summary>
    [Range(1, 90)]
    public int RefreshTokenDays { get; init; } = 14;

    internal SymmetricSecurityKey CreateSecurityKey() => new(Encoding.UTF8.GetBytes(Key));
}
