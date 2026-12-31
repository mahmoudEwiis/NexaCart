using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using NexaCart.API.Authorization;
using NexaCart.Application.Auth;
using NexaCart.Application.Common.Interfaces;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Insights;
using NexaCart.Application.Users;

namespace NexaCart.API.Controllers.Admin;

[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/admin/dashboard")]
public sealed class AdminDashboardController(
    IDashboardService dashboard, IPermissionService permissions, ICurrentUser currentUser) : AdminControllerBase
{
    /// <summary>Returns the numbers of the last days. What the employee may not see is null.</summary>
    [HttpGet]
    [HasPermission(Permissions.DashboardRead)]
    [ProducesResponseType<ApiResponse<DashboardResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Get([FromQuery] DashboardQuery query, CancellationToken cancellationToken)
    {
        var granted = await permissions.FindForSessionAsync(currentUser.Id, currentUser.SessionId, cancellationToken)
            ?? throw AuthErrors.SessionEnded();
        return Success(await dashboard.GetAsync(query, granted, cancellationToken), "The dashboard");
    }
}
