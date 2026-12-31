using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using NexaCart.API.Authorization;
using NexaCart.Application.Auth;
using NexaCart.Application.Common.Interfaces;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Insights;
using NexaCart.Application.Users;

namespace NexaCart.API.Controllers.Admin;

/// <summary>One of the permissions opens this, but each report needs its own.</summary>
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/admin/reports/{type}")]
[HasPermission(Permissions.SalesReportsRead, Permissions.ProductReportsRead, Permissions.InventoryReportsRead)]
public sealed class AdminReportsController(
    IReportService reports, IPermissionService permissions, ICurrentUser currentUser) : AdminControllerBase
{
    /// <summary>Returns a page of a report, with the totals of all pages.</summary>
    [HttpGet]
    [ProducesResponseType<ApiResponse<ReportResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Get(
        ReportType type, [FromQuery] ReportQuery query, CancellationToken cancellationToken) =>
        Success(
            await reports.GetAsync(type, query, await GetGrantedAsync(cancellationToken), cancellationToken),
            "The report");

    /// <summary>Returns the whole report as an Excel file.</summary>
    [HttpGet("excel")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, ReportFile.ContentType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Export(
        ReportType type, [FromQuery] ReportQuery query, CancellationToken cancellationToken)
    {
        var file = await reports.ExportAsync(
            type, query, await GetGrantedAsync(cancellationToken), cancellationToken);
        return File(file.Content, ReportFile.ContentType, file.Name);
    }

    private async Task<IReadOnlyList<string>> GetGrantedAsync(CancellationToken cancellationToken) =>
        await permissions.FindForSessionAsync(currentUser.Id, currentUser.SessionId, cancellationToken)
            ?? throw AuthErrors.SessionEnded();
}
