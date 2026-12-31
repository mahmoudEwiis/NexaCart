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
    /// <summary>Lists all governorates, in English and Arabic. See shipping for where the store delivers.</summary>
    [HttpGet]
    [ProducesResponseType<ApiResponse<IReadOnlyList<GovernorateResponse>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) =>
        Success(await addresses.GetGovernoratesAsync(cancellationToken), "Governorates");
}
