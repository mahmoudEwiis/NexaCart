using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Auditing;
using NexaCart.Application.Common.Interfaces;
using NexaCart.Application.Common.Models;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Auditing;

internal sealed class AuditLog(ApplicationDbContext db, ICurrentUser currentUser, TimeProvider clock)
    : IAuditLog, IAuditLogReader
{
    public void Record(
        string action, string entityName, object entityId, object? details = null, Guid? userId = null) =>
        db.AuditLogs.Add(new AuditLogEntry
        {
            UserId = userId ?? currentUser.OptionalId,
            Action = action,
            EntityName = entityName,
            EntityId = Convert.ToString(entityId, CultureInfo.InvariantCulture)!,
            Details = details is null ? null : JsonSerializer.Serialize(details, JsonSerializerOptions.Web),
            CreatedAt = clock.GetUtcNow()
        });

    public async Task<PagedResult<AuditLogResponse>> GetAsync(
        AuditLogQuery query, CancellationToken cancellationToken)
    {
        var entries = db.AuditLogs.AsNoTracking();

        if (query.UserId is not null)
        {
            entries = entries.Where(entry => entry.UserId == query.UserId);
        }

        if (!string.IsNullOrEmpty(query.Action))
        {
            entries = entries.Where(entry => entry.Action == query.Action);
        }

        if (!string.IsNullOrEmpty(query.EntityName))
        {
            entries = entries.Where(entry => entry.EntityName == query.EntityName);
        }

        if (!string.IsNullOrEmpty(query.EntityId))
        {
            entries = entries.Where(entry => entry.EntityId == query.EntityId);
        }

        if (query.FromDate is not null)
        {
            entries = entries.Where(entry => entry.CreatedAt >= query.FromDate);
        }

        if (query.ToDate is not null)
        {
            entries = entries.Where(entry => entry.CreatedAt < query.ToDate);
        }

        var totalCount = await entries.CountAsync(cancellationToken);
        var page = await entries
            .OrderByDescending(entry => entry.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(entry => new
            {
                Entry = entry,
                UserName = db.Users.Where(user => user.Id == entry.UserId).Select(user => user.FullName).FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<AuditLogResponse>(
            [.. page.Select(item => ToResponse(item.Entry, item.UserName))], query.Page, query.PageSize, totalCount);
    }

    private static AuditLogResponse ToResponse(AuditLogEntry entry, string? userName) => new(
        entry.Id,
        entry.Action,
        entry.EntityName,
        entry.EntityId,
        entry.Details is null ? null : JsonSerializer.Deserialize<JsonElement>(entry.Details),
        entry.UserId,
        userName,
        entry.CreatedAt);
}
