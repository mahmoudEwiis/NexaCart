namespace NexaCart.Application.Insights;

/// <summary>What employees see first.</summary>
public interface IDashboardService
{
    /// <summary>Returns only what the permissions allow.</summary>
    Task<DashboardResponse> GetAsync(
        DashboardQuery query, IReadOnlyList<string> permissions, CancellationToken cancellationToken);
}
