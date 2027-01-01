using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Orders;
using NexaCart.Application.Returns;
using NexaCart.Domain.Returns;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Returns;

internal sealed class ReturnService(ApplicationDbContext db, ReturnPolicy policy, ReturnReader reader) : IReturnService
{
    public async Task<ReturnResponse> CreateAsync(
        Guid userId, CreateReturnRequest request, CancellationToken cancellationToken)
    {
        var id = await db.InTransactionAsync(async ct =>
        {
            // Two requests at the same moment must not return the same piece.
            await db.LockAsync($"returns:{request.OrderId}", ct);
            var order = await db.Orders.AsNoTracking()
                .AsSplitQuery()
                .Include(order => order.Items)
                .Include(order => order.History)
                .SingleOrDefaultAsync(order => order.Id == request.OrderId && order.UserId == userId, ct)
                ?? throw OrderErrors.NotFound();
            var returnable = await policy.CheckAsync(order, ct);
            if (returnable.HasOpen)
            {
                throw ReturnErrors.AlreadyOpen();
            }

            if (returnable.Until is null)
            {
                throw ReturnErrors.NotReturnable();
            }

            // An item of another order has no pieces left either.
            if (request.Items.Any(item => item.Quantity > returnable.Quantities.GetValueOrDefault(item.OrderItemId)))
            {
                throw ReturnErrors.TooMany();
            }

            var added = ReturnRequest.Open(
                order.Id,
                request.Reason,
                string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim(),
                [
                    .. request.Items.Select(item => new ReturnItem
                    {
                        OrderItemId = item.OrderItemId,
                        Quantity = item.Quantity
                    })
                ]);
            db.ReturnRequests.Add(added);
            await db.SaveChangesAsync(ct);
            return added.Id;
        }, cancellationToken);
        return await GetAsync(userId, id, cancellationToken);
    }

    public async Task<PagedResult<ReturnResponse>> GetAllAsync(
        Guid userId, MyReturnsQuery query, CancellationToken cancellationToken)
    {
        var requests = Of(userId);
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
        return new PagedResult<ReturnResponse>(
            [.. page.Select(found => found.Return)], query.Page, query.PageSize, totalCount);
    }

    public async Task<ReturnResponse> GetAsync(Guid userId, Guid id, CancellationToken cancellationToken) =>
        (await reader.ReadAsync(Of(userId).Where(request => request.Id == id), cancellationToken)) is [var found]
            ? found.Return
            : throw ReturnErrors.NotFound();

    public async Task<ReturnResponse> CancelAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        var request = await Of(userId).SingleOrDefaultAsync(request => request.Id == id, cancellationToken)
            ?? throw ReturnErrors.NotFound();
        request.Cancel();
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw ReturnErrors.Changed(exception);
        }

        return await GetAsync(userId, id, cancellationToken);
    }

    private IQueryable<ReturnRequest> Of(Guid userId) => db.ReturnRequests.Where(
        request => db.Orders.Any(order => order.Id == request.OrderId && order.UserId == userId));
}
