using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using NexaCart.Application.Common.Interfaces;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Shipping;

namespace NexaCart.API.Controllers;

/// <summary>The signed-in user's saved addresses.</summary>
[ApiVersion(1.0)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class AddressesController(IAddressService addresses, ICurrentUser currentUser) : ApiControllerBase
{
    /// <summary>Lists the addresses, the default first.</summary>
    [HttpGet]
    [ProducesResponseType<ApiResponse<IReadOnlyList<AddressResponse>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) =>
        Success(await addresses.GetAllAsync(currentUser.Id, cancellationToken), "Saved addresses");

    /// <summary>Returns one address.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<ApiResponse<AddressResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Success(await addresses.GetAsync(currentUser.Id, id, cancellationToken), "The address");

    /// <summary>Saves an address. The first one becomes the default.</summary>
    [HttpPost]
    [ProducesResponseType<ApiResponse<AddressResponse>>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(AddressRequest request, CancellationToken cancellationToken)
    {
        var address = await addresses.CreateAsync(currentUser.Id, request, cancellationToken);
        return CreatedResponse(nameof(Get), new { id = address.Id }, address, "The address was saved");
    }

    /// <summary>Replaces an address. It stays the default if it was.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<ApiResponse<AddressResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Update(Guid id, AddressRequest request, CancellationToken cancellationToken) =>
        Success(
            await addresses.UpdateAsync(currentUser.Id, id, request, cancellationToken), "The address was saved");

    /// <summary>Makes an address the default, in place of the current one.</summary>
    [HttpPut("{id:guid}/default")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetDefault(Guid id, CancellationToken cancellationToken)
    {
        await addresses.SetDefaultAsync(currentUser.Id, id, cancellationToken);
        return NoContent();
    }

    /// <summary>Deletes an address. Orders that were sent there keep their own copy.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await addresses.DeleteAsync(currentUser.Id, id, cancellationToken);
        return NoContent();
    }
}
