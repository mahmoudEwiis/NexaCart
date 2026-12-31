using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Orders;
using NexaCart.Application.Returns;
using NexaCart.Domain.Payments;
using NexaCart.Domain.Returns;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Returns;

/// <summary>Reads returns with everything in them, for customers and employees alike.</summary>
internal sealed class ReturnReader(ApplicationDbContext db)
{
    /// <param name="requests">Which ones, in the order of the answer.</param>
    /// <param name="cancellationToken">Stops the queries.</param>
    public async Task<List<AdminReturnResponse>> ReadAsync(
        IQueryable<ReturnRequest> requests, CancellationToken cancellationToken)
    {
        var found = await requests.AsNoTracking().Include(request => request.Items).ToListAsync(cancellationToken);
        var ids = found.Select(request => request.Id).ToList();
        var orderIds = found.Select(request => request.OrderId).Distinct().ToList();

        var orders = await db.Orders.AsNoTracking()
            .Include(order => order.Items)
            .Where(order => orderIds.Contains(order.Id))
            .ToDictionaryAsync(order => order.Id, cancellationToken);
        var userIds = orders.Values.Select(order => order.UserId).Distinct().ToList();
        var customers = await db.Users
            .Where(user => userIds.Contains(user.Id))
            .Select(user => new OrderCustomerResponse(user.Id, user.FullName, user.Email, user.PhoneNumber))
            .ToDictionaryAsync(customer => customer.Id, cancellationToken);
        var refunded = await db.Refunds
            .Where(refund => refund.ReturnRequestId != null
                && ids.Contains(refund.ReturnRequestId.Value)
                && refund.Status != RefundStatus.Failed)
            .GroupBy(refund => refund.ReturnRequestId!.Value)
            .Select(same => new { same.Key, Amount = same.Sum(refund => refund.Amount) })
            .ToDictionaryAsync(same => same.Key, same => same.Amount, cancellationToken);

        return
        [
            .. found.Select(request =>
            {
                var order = orders[request.OrderId];
                List<ReturnItemResponse> items =
                [
                    .. request.Items.OrderBy(item => item.Id).Select(item =>
                    {
                        var ordered = order.Items.Single(ordered => ordered.Id == item.OrderItemId);
                        return new ReturnItemResponse(
                            item.Id,
                            item.OrderItemId,
                            ordered.Sku,
                            ordered.ProductName,
                            ordered.ProductNameAr,
                            ordered.VariantDescription,
                            ordered.VariantDescriptionAr,
                            item.Quantity,
                            ordered.PaidFor(item.Quantity),
                            item.RestockedQuantity);
                    })
                ];
                return new AdminReturnResponse(
                    new ReturnResponse(
                        request.Id,
                        request.OrderId,
                        order.Number,
                        request.Status,
                        request.Reason,
                        request.Comment,
                        request.Answer,
                        items,
                        items.Sum(item => item.Value),
                        refunded.GetValueOrDefault(request.Id),
                        request.Status is ReturnStatus.Requested or ReturnStatus.Approved,
                        request.CreatedAt),
                    customers[order.UserId],
                    request.RowVersion);
            })
        ];
    }
}
