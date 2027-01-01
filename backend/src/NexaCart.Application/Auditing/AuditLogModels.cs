using System.Text.Json;
using FluentValidation;
using NexaCart.Application.Common.Models;

namespace NexaCart.Application.Auditing;

/// <summary>Includes records from FromDate up to, but not including, ToDate.</summary>
public sealed record AuditLogQuery : PageRequest
{
    public Guid? UserId { get; init; }

    public string? Action { get; init; }

    public string? EntityName { get; init; }

    public string? EntityId { get; init; }

    public DateTimeOffset? FromDate { get; init; }

    public DateTimeOffset? ToDate { get; init; }
}

public sealed class AuditLogQueryValidator : PageRequestValidator<AuditLogQuery>
{
    public AuditLogQueryValidator() =>
        RuleFor(query => query.ToDate).GreaterThan(query => query.FromDate).When(query => query.FromDate is not null);
}

/// <param name="Id">Newer records have a higher one.</param>
/// <param name="Action">One of <see cref="AuditActions"/>.</param>
/// <param name="EntityName">The kind of thing that changed, such as "User".</param>
/// <param name="EntityId">The id of the thing that changed.</param>
/// <param name="AccountName">Whose account changed. Null for everything that isn't an account.</param>
/// <param name="Details">What changed.</param>
/// <param name="UserId">Who did it. Null when the system did it.</param>
/// <param name="UserName">What the user is called.</param>
/// <param name="CreatedAt">When it happened.</param>
public sealed record AuditLogResponse(
    long Id,
    string Action,
    string EntityName,
    string EntityId,
    string? AccountName,
    JsonElement? Details,
    Guid? UserId,
    string? UserName,
    DateTimeOffset CreatedAt);

public interface IAuditLogReader
{
    /// <summary>Returns the newest records first.</summary>
    Task<PagedResult<AuditLogResponse>> GetAsync(AuditLogQuery query, CancellationToken cancellationToken);
}
