using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using NexaCart.Application.Auth;
using NexaCart.Application.Common.Interfaces;
using NexaCart.Application.Common.Models;

namespace NexaCart.API.Controllers;

/// <summary>An ended session can't be refreshed, but its last access token works until it expires.</summary>
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/auth/sessions")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class SessionsController(ISessionService sessions, ICurrentUser currentUser) : ApiControllerBase
{
    /// <summary>Lists the devices the user is signed in on, the last used first.</summary>
    [HttpGet]
    [ProducesResponseType<ApiResponse<IReadOnlyList<SessionResponse>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) => Success(
        await sessions.GetActiveAsync(currentUser.Id, currentUser.SessionId, cancellationToken), "Active sessions");

    /// <summary>Signs one device out.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> End(Guid id, CancellationToken cancellationToken)
    {
        await sessions.EndAsync(currentUser.Id, id, cancellationToken);
        return NoContent();
    }

    /// <summary>Signs every device out except this one.</summary>
    [HttpDelete("others")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> EndOthers(CancellationToken cancellationToken)
    {
        await sessions.EndOthersAsync(currentUser.Id, currentUser.SessionId, cancellationToken);
        return NoContent();
    }
}
