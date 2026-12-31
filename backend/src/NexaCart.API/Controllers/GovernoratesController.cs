using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Shipping;

namespace NexaCart.API.Controllers;

[ApiVersion(1.0)]
[AllowAnonymous]
public sealed class GovernoratesController(IAddressService addresses) : ApiControllerBase
{
    /// <summary>Lists the governorates the store delivers to, in English and Arabic.</summary>
    [HttpGet]
    [ProducesResponseType<ApiResponse<IReadOnlyList<GovernorateResponse>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) =>
        Success(await addresses.GetGovernoratesAsync(cancellationToken), "Governorates");
}
