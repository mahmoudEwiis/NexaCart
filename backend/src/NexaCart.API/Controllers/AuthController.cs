using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NexaCart.API.Common;
using NexaCart.API.RateLimiting;
using NexaCart.Application.Auth;
using NexaCart.Application.Common.Interfaces;
using NexaCart.Application.Common.Models;

namespace NexaCart.API.Controllers;

[ApiVersion(1.0)]
public sealed class AuthController(IAuthService auth, ICurrentUser currentUser) : ApiControllerBase
{
    /// <summary>Creates a customer account.</summary>
    [AllowAnonymous]
    [HttpPost("register")]
    [EnableRateLimiting(RateLimitingExtensions.CredentialsPolicy)]
    [ProducesResponseType<ApiResponse<UserResponse>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        var user = await auth.RegisterAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, ApiResponse.Ok(user, "The account was created"));
    }

    /// <summary>Returns an access token, and sets the refresh token in a cookie.</summary>
    [AllowAnonymous]
    [HttpPost("login")]
    [EnableRateLimiting(RateLimitingExtensions.CredentialsPolicy)]
    [ProducesResponseType<ApiResponse<LoginResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var tokens = await auth.LoginAsync(request, Request.Headers.UserAgent, cancellationToken);
        RefreshTokenCookie.Write(Response, tokens);
        return Success(tokens.Response, "Signed in");
    }

    /// <summary>Exchanges the refresh token cookie for a new access token and a new cookie.</summary>
    [AllowAnonymous]
    [HttpPost("refresh-token")]
    [EnableRateLimiting(RateLimitingExtensions.SessionPolicy)]
    [ProducesResponseType<ApiResponse<LoginResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Refresh(CancellationToken cancellationToken)
    {
        var tokens = await auth.RefreshAsync(RefreshTokenCookie.Read(Request), cancellationToken);
        RefreshTokenCookie.Write(Response, tokens);
        return Success(tokens.Response, "The session was refreshed");
    }

    /// <summary>Ends the session. Works without an access token, because it may have expired by then.</summary>
    [AllowAnonymous]
    [HttpPost("logout")]
    [EnableRateLimiting(RateLimitingExtensions.SessionPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await auth.LogoutAsync(RefreshTokenCookie.Read(Request), cancellationToken);
        RefreshTokenCookie.Delete(Response);
        return NoContent();
    }

    /// <summary>Returns the signed-in user.</summary>
    [HttpGet("me")]
    [ProducesResponseType<ApiResponse<UserResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Me(CancellationToken cancellationToken) =>
        Success(await auth.GetUserAsync(currentUser.Id, cancellationToken), "The signed-in user");

    /// <summary>Changes the signed-in user's name, phone number and email language.</summary>
    [HttpPut("me")]
    [ProducesResponseType<ApiResponse<UserResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateMe(UpdateProfileRequest request, CancellationToken cancellationToken) =>
        Success(await auth.UpdateProfileAsync(currentUser.Id, request, cancellationToken), "The profile was saved");
}
