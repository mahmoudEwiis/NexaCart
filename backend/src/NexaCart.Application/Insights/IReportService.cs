namespace NexaCart.Application.Insights;

/// <summary>Reports for employees. The page and the file of a report always have the same numbers.</summary>
public interface IReportService
{
    /// <param name="type">What it is about.</param>
    /// <param name="query">The days, the language and the page.</param>
    /// <param name="permissions">What the employee can do.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<ReportResponse> GetAsync(
        ReportType type, ReportQuery query, IReadOnlyList<string> permissions, CancellationToken cancellationToken);

    /// <summary>Makes an Excel file with all rows. It is recorded who took it out of the store.</summary>
    Task<ReportFile> ExportAsync(
        ReportType type, ReportQuery query, IReadOnlyList<string> permissions, CancellationToken cancellationToken);
}
