using System.Globalization;
using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace NexaCart.Infrastructure.Identity;

internal sealed class AccessTokenIssuer(IOptions<JwtOptions> options, TimeProvider clock)
{
    public const string RoleClaim = "role";

    private readonly JsonWebTokenHandler _handler = new();

    public (string Token, DateTimeOffset ExpiresAt) Issue(int userId, Guid sessionId, IEnumerable<string> roles)
    {
        var settings = options.Value;
        var now = clock.GetUtcNow();
        var expiresAt = now.AddMinutes(settings.AccessTokenMinutes);

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, userId.ToString(CultureInfo.InvariantCulture)),
                new Claim(JwtRegisteredClaimNames.Sid, sessionId.ToString()),
                .. roles.Select(role => new Claim(RoleClaim, role))
            ]),
            SigningCredentials = new SigningCredentials(settings.CreateSecurityKey(), SecurityAlgorithms.HmacSha256)
        });

        return (token, expiresAt);
    }
}
