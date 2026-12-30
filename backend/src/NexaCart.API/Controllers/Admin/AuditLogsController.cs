using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using NexaCart.API.Authorization;
using NexaCart.Application.Auditing;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Users;

namespace NexaCart.API.Controllers.Admin;

[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/admin/audit-logs")]
[HasPermission(Permissions.AuditRead)]
public sealed class AuditLogsController(IAuditLogReader auditLog) : AdminControllerBase
{
    /// <summary>Returns the sensitive actions that match the filters, the newest first.</summary>
    [HttpGet]
    [ProducesResponseType<ApiResponse<PagedResult<AuditLogResponse>>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAll([FromQuery] AuditLogQuery query, CancellationToken cancellationToken) =>
        Success(await auditLog.GetAsync(query, cancellationToken), "Audit log");
}
