using NexaCart.Application.Auth;
using NexaCart.Application.Common.Interfaces;

namespace NexaCart.API.Common;

public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public int Id => OptionalId ?? throw AuthErrors.SessionEnded();

    // The JWT options use the user id as the name claim.
    public int? OptionalId => int.TryParse(accessor.HttpContext?.User.Identity?.Name, out var id) ? id : null;

    public Guid SessionId => Guid.TryParse(accessor.HttpContext?.User.FindFirst("sid")?.Value, out var id)
        ? id
        : throw AuthErrors.SessionEnded();
}
