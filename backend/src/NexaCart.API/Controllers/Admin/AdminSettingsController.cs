using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using NexaCart.API.Authorization;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Settings;
using NexaCart.Application.Users;

namespace NexaCart.API.Controllers.Admin;

[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/admin/settings")]
[HasPermission(Permissions.SettingsManage)]
public sealed class AdminSettingsController(IStoreSettingsService settings) : AdminControllerBase
{
    /// <summary>Returns the rules for tax, free delivery, payments and returns.</summary>
    [HttpGet]
    [ProducesResponseType<ApiResponse<StoreSettingsModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) =>
        Success(await settings.GetAsync(cancellationToken), "Settings");

    /// <summary>Replaces all of them. Orders that already exist don't change.</summary>
    [HttpPut]
    [ProducesResponseType<ApiResponse<StoreSettingsModel>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update(StoreSettingsModel request, CancellationToken cancellationToken) =>
        Success(await settings.UpdateAsync(request, cancellationToken), "The settings were saved");
}
