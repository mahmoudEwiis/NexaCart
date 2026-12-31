using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Shipping;

namespace NexaCart.API.Controllers;

[ApiVersion(1.0)]
[AllowAnonymous]
public sealed class ShippingController(IShippingService shipping) : ApiControllerBase
{
    /// <summary>Returns the governorates the store delivers to with their prices, and when delivery is free.</summary>
    [HttpGet]
    [ProducesResponseType<ApiResponse<ShippingInfoResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) =>
        Success(await shipping.GetInfoAsync(cancellationToken), "Shipping prices");
}
