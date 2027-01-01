using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Auditing;
using NexaCart.Application.Common.Interfaces;
using NexaCart.Application.Common.Models;
using NexaCart.Infrastructure.Identity;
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

        var accounts = await FindAccountsAsync(page.Select(item => item.Entry), cancellationToken);
        return new PagedResult<AuditLogResponse>(
            [
                .. page.Select(item => ToResponse(
                    item.Entry, item.UserName, accounts.GetValueOrDefault(item.Entry.EntityId)))
            ],
            query.Page,
            query.PageSize,
            totalCount);
    }

    /// <summary>The names of the accounts that the records are about.</summary>
    private async Task<Dictionary<string, string>> FindAccountsAsync(
        IEnumerable<AuditLogEntry> entries, CancellationToken cancellationToken)
    {
        var ids = entries
            .Where(entry => entry.EntityName == AccountStatus.EntityName)
            .Select(entry => Guid.TryParse(entry.EntityId, out var id) ? id : Guid.Empty)
            .Distinct()
            .ToList();
        return ids.Count == 0
            ? []
            : await db.Users
                .Where(user => ids.Contains(user.Id))
                .Select(user => new { user.Id, user.FullName })
                .ToDictionaryAsync(
                    user => user.Id.ToString(),
                    user => user.FullName,
                    StringComparer.OrdinalIgnoreCase,
                    cancellationToken);
    }

    private static AuditLogResponse ToResponse(AuditLogEntry entry, string? userName, string? accountName) => new(
        entry.Id,
        entry.Action,
        entry.EntityName,
        entry.EntityId,
        accountName,
        entry.Details is null ? null : JsonSerializer.Deserialize<JsonElement>(entry.Details),
        entry.UserId,
        userName,
        entry.CreatedAt);
}
