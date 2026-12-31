using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using NexaCart.API.Authorization;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Shipping;
using NexaCart.Application.Users;

namespace NexaCart.API.Controllers.Admin;

[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/admin/shipping-rates")]
[HasPermission(Permissions.SettingsManage)]
public sealed class AdminShippingRatesController(IShippingService shipping) : AdminControllerBase
{
    /// <summary>Lists every governorate with its delivery price, which is null where the store doesn't deliver.</summary>
    [HttpGet]
    [ProducesResponseType<ApiResponse<IReadOnlyList<ShippingRateResponse>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) =>
        Success(await shipping.GetRatesAsync(cancellationToken), "Shipping prices");

    /// <summary>Changes the listed prices, all or none. A null price stops the delivery there.</summary>
    [HttpPut]
    [ProducesResponseType<ApiResponse<IReadOnlyList<ShippingRateResponse>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Update(ShippingRatesRequest request, CancellationToken cancellationToken) =>
        Success(await shipping.UpdateRatesAsync(request, cancellationToken), "The shipping prices were saved");
}
