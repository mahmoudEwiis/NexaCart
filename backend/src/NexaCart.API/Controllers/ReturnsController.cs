using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using NexaCart.Application.Common.Interfaces;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Returns;

namespace NexaCart.API.Controllers;

/// <summary>What the signed-in customer gives back after a delivery.</summary>
[ApiVersion(1.0)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class ReturnsController(IReturnService returns, ICurrentUser currentUser) : ApiControllerBase
{
    /// <summary>Asks the store to take back some items of a delivered order.</summary>
    [HttpPost]
    [ProducesResponseType<ApiResponse<ReturnResponse>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(CreateReturnRequest request, CancellationToken cancellationToken)
    {
        var added = await returns.CreateAsync(currentUser.Id, request, cancellationToken);
        return CreatedResponse(nameof(Get), new { id = added.Id }, added, "The return was requested");
    }

    /// <summary>Lists the customer's returns, the newest first.</summary>
    [HttpGet]
    [ProducesResponseType<ApiResponse<PagedResult<ReturnResponse>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAll(
        [FromQuery] MyReturnsQuery query, CancellationToken cancellationToken) =>
        Success(await returns.GetAllAsync(currentUser.Id, query, cancellationToken), "The returns");

    /// <summary>Returns one of the customer's returns.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<ApiResponse<ReturnResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Success(await returns.GetAsync(currentUser.Id, id, cancellationToken), "The return");

    /// <summary>Keeps the items after all, as long as the store doesn't have them.</summary>
    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType<ApiResponse<ReturnResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken) =>
        Success(await returns.CancelAsync(currentUser.Id, id, cancellationToken), "The return was cancelled");
}
