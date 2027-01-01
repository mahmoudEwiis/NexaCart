using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Images;
using NexaCart.Application.Orders;
using NexaCart.Application.Returns;
using NexaCart.Domain.Payments;
using NexaCart.Domain.Returns;
using NexaCart.Infrastructure.Images;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Returns;

/// <summary>Reads returns with everything in them, for customers and employees alike.</summary>
internal sealed class ReturnReader(ApplicationDbContext db, ImageStore images)
{
    /// <summary>
    /// Those whose items the store has without giving anything back, as long as the payment has something left. Giving
    /// back less than the customer paid is a choice of the store, so the rest isn't due.
    /// </summary>
    public IQueryable<ReturnRequest> WhereRefundDue(IQueryable<ReturnRequest> requests) =>
        requests.Where(request => request.Status == ReturnStatus.Received
            && !db.Refunds.Any(refund =>
                refund.ReturnRequestId == request.Id && refund.Status != RefundStatus.Failed)
            && db.Payments.Any(payment => payment.OrderId == request.OrderId
                && payment.Status == PaymentStatus.Paid
                && payment.RefundedAmount < payment.Amount));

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

        var due = await WhereRefundDue(db.ReturnRequests.Where(request => ids.Contains(request.Id)))
            .Select(request => request.Id)
            .ToHashSetAsync(cancellationToken);
        var orderItemIds = found.SelectMany(request => request.Items).Select(item => item.OrderItemId).ToHashSet();
        var variantIds = orders.Values
            .SelectMany(order => order.Items)
            .Where(item => orderItemIds.Contains(item.Id))
            .Select(item => item.ProductVariantId)
            .Distinct()
            .ToList();
        var imageKeys = await (
            from variant in db.ProductVariants
            where variantIds.Contains(variant.Id)
            join product in db.Products on variant.ProductId equals product.Id
            select new
            {
                variant.Id,
                Key = product.Images.Where(image => image.IsPrimary).Select(image => image.ImageKey).FirstOrDefault()
            }).ToDictionaryAsync(variant => variant.Id, variant => variant.Key, cancellationToken);

        return
        [
            .. found.Select(request =>
            {
                var order = orders[request.OrderId];
                List<ReturnItemResponse> items =
                [
                    .. order.Items.OrderBy(item => item.Position).Join(
                        request.Items,
                        ordered => ordered.Id,
                        item => item.OrderItemId,
                        (ordered, item) => new ReturnItemResponse(
                            item.Id,
                            item.OrderItemId,
                            ordered.Sku,
                            ordered.ProductName,
                            ordered.ProductNameAr,
                            ordered.VariantDescription,
                            ordered.VariantDescriptionAr,
                            ImageResponse.From(images.BaseUrl, imageKeys[ordered.ProductVariantId]),
                            item.Quantity,
                            ordered.PaidFor(item.Quantity),
                            item.RestockedQuantity))
                ];
                var value = items.Sum(item => item.Value);
                var givenBack = refunded.GetValueOrDefault(request.Id);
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
                        value,
                        givenBack,
                        request.Status is ReturnStatus.Requested or ReturnStatus.Approved,
                        request.CreatedAt),
                    customers[order.UserId],
                    request.Status == ReturnStatus.Received ? Math.Max(0, value - givenBack) : 0,
                    due.Contains(request.Id),
                    request.RowVersion);
            })
        ];
    }
}
