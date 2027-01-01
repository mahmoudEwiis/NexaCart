using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Auditing;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Inventory;
using NexaCart.Application.Returns;
using NexaCart.Domain.Returns;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Returns;

internal sealed class ReturnAdminService(
    ApplicationDbContext db, ReturnReader reader, IOrderStock stock, IAuditLog audit) : IReturnAdminService
{
    public async Task<PagedResult<AdminReturnResponse>> GetAllAsync(
        AdminReturnsQuery query, CancellationToken cancellationToken)
    {
        var requests = Find(query.Search);
        if (query.Status is not null)
        {
            requests = requests.Where(request => request.Status == query.Status);
        }

        if (query.RefundDue is not null)
        {
            var due = reader.WhereRefundDue(db.ReturnRequests).Select(request => request.Id);
            requests = query.RefundDue.Value
                ? requests.Where(request => due.Contains(request.Id))
                : requests.Where(request => !due.Contains(request.Id));
        }

        if (query.OrderId is not null)
        {
            requests = requests.Where(request => request.OrderId == query.OrderId);
        }

        var totalCount = await requests.CountAsync(cancellationToken);
        var page = await reader.ReadAsync(
            requests
                .OrderByDescending(request => request.CreatedAt)
                .ThenByDescending(request => request.Id)
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize),
            cancellationToken);
        return new PagedResult<AdminReturnResponse>(page, query.Page, query.PageSize, totalCount);
    }

    public async Task<AdminReturnCounts> CountAsync(
        AdminReturnCountsQuery query, CancellationToken cancellationToken)
    {
        var requests = Find(query.Search);
        return new AdminReturnCounts(
            await requests.CountAsync(request => request.Status == ReturnStatus.Requested, cancellationToken),
            await requests.CountAsync(request => request.Status == ReturnStatus.Approved, cancellationToken),
            await reader.WhereRefundDue(requests).CountAsync(cancellationToken));
    }

    public async Task<AdminReturnResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await reader.ReadAsync(db.ReturnRequests.Where(request => request.Id == id), cancellationToken) is [var found]
            ? found
            : throw ReturnErrors.NotFound();

    public Task<AdminReturnResponse> ApproveAsync(
        Guid id, ApproveReturnRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(id, request.Version, AuditActions.ReturnApproved, (stored, _) =>
        {
            stored.Approve(string.IsNullOrWhiteSpace(request.Answer) ? null : request.Answer.Trim());
            return Task.CompletedTask;
        }, cancellationToken);

    public Task<AdminReturnResponse> RejectAsync(
        Guid id, RejectReturnRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(id, request.Version, AuditActions.ReturnRejected, (stored, _) =>
        {
            stored.Reject(request.Answer.Trim());
            return Task.CompletedTask;
        }, cancellationToken);

    public Task<AdminReturnResponse> ReceiveAsync(
        Guid id, ReceiveReturnRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(id, request.Version, AuditActions.ReturnReceived, async (stored, ct) =>
        {
            stored.Receive(request.Restock.ToDictionary(item => item.Id, item => item.Quantity));
            // Locks the return, so only one of two employees gets to the stock.
            await db.SaveChangesAsync(ct);
            var orderItemIds = stored.Items.Select(item => item.OrderItemId).ToList();
            var variantIds = await db.Orders
                .Where(order => order.Id == stored.OrderId)
                .SelectMany(order => order.Items)
                .Where(item => orderItemIds.Contains(item.Id))
                .ToDictionaryAsync(item => item.Id, item => item.ProductVariantId, ct);
            await stock.RestockItemsAsync(
                stored.OrderId,
                [
                    .. stored.Items.Select(
                        item => new OrderStockItem(variantIds[item.OrderItemId], item.RestockedQuantity!.Value))
                ],
                ct);
        }, cancellationToken);

    private IQueryable<ReturnRequest> Find(string? text)
    {
        var requests = db.ReturnRequests.AsQueryable();
        if (string.IsNullOrWhiteSpace(text))
        {
            return requests;
        }

        var search = text.Trim();
        return
            from request in requests
            join order in db.Orders on request.OrderId equals order.Id
            join customer in db.Users on order.UserId equals customer.Id
            where order.Number.Contains(search)
                || customer.FullName.Contains(search)
                || customer.Email!.Contains(search)
                || customer.PhoneNumber!.Contains(search)
            select request;
    }

    /// <summary>Changes the return that the employee saw, or nothing.</summary>
    private async Task<AdminReturnResponse> ChangeAsync(
        Guid id,
        byte[] version,
        string auditAction,
        Func<ReturnRequest, CancellationToken, Task> change,
        CancellationToken cancellationToken)
    {
        try
        {
            await db.InTransactionAsync(async ct =>
            {
                var stored = await db.ReturnRequests
                    .Include(request => request.Items)
                    .SingleOrDefaultAsync(request => request.Id == id, ct)
                    ?? throw ReturnErrors.NotFound();
                if (!stored.RowVersion.AsSpan().SequenceEqual(version))
                {
                    throw ReturnErrors.Changed();
                }

                await change(stored, ct);
                audit.Record(
                    auditAction, nameof(ReturnRequest), id, new { stored.OrderId, stored.Answer });
                await db.SaveChangesAsync(ct);
                return id;
            }, cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw ReturnErrors.Changed(exception);
        }

        return await GetAsync(id, cancellationToken);
    }
}
