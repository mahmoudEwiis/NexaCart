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

/// <summary>The user is null when the system did it.</summary>
public sealed record AuditLogResponse(
    long Id,
    string Action,
    string EntityName,
    string EntityId,
    JsonElement? Details,
    Guid? UserId,
    string? UserName,
    DateTimeOffset CreatedAt);

public interface IAuditLogReader
{
    /// <summary>Returns the newest records first.</summary>
    Task<PagedResult<AuditLogResponse>> GetAsync(AuditLogQuery query, CancellationToken cancellationToken);
}
