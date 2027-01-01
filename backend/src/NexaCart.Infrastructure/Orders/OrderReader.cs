using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Images;
using NexaCart.Application.Orders;
using NexaCart.Application.Payments;
using NexaCart.Domain.Orders;
using NexaCart.Domain.Payments;
using NexaCart.Infrastructure.Images;
using NexaCart.Infrastructure.Persistence;
using NexaCart.Infrastructure.Returns;

namespace NexaCart.Infrastructure.Orders;

/// <summary>Reads one order with everything in it, for customers and employees alike.</summary>
internal sealed class OrderReader(ApplicationDbContext db, ImageStore images, ReturnPolicy policy)
{
    /// <param name="orders">The orders that the user may see.</param>
    /// <param name="id">The order to read.</param>
    /// <param name="cancellationToken">Stops the query.</param>
    public static async Task<Order> FindAsync(
        IQueryable<Order> orders, Guid id, CancellationToken cancellationToken) =>
        await orders
            .AsNoTracking()
            .AsSplitQuery()
            .Include(order => order.Items)
            .Include(order => order.History)
            .SingleOrDefaultAsync(order => order.Id == id, cancellationToken)
            ?? throw OrderErrors.NotFound();

    public async Task<OrderResponse> ToResponseAsync(Order order, CancellationToken cancellationToken)
    {
        var variantIds = order.Items.Select(item => item.ProductVariantId).ToList();
        var products = await (
            from variant in db.ProductVariants
            where variantIds.Contains(variant.Id)
            join product in db.Products on variant.ProductId equals product.Id
            select new
            {
                variant.Id,
                Slug = product.IsActive && product.IsPublished ? product.Slug : null,
                ImageKey = product.Images.Where(image => image.IsPrimary).Select(image => image.ImageKey).FirstOrDefault()
            }).ToDictionaryAsync(product => product.Id, cancellationToken);

        var returnable = await policy.CheckAsync(order, cancellationToken);
        var canReturn = returnable is { Until: not null, HasOpen: false };
        var refunds = await (
            from refund in db.Refunds
            join payment in db.Payments on refund.PaymentId equals payment.Id
            where payment.OrderId == order.Id
            orderby refund.CreatedAt
            select new OrderRefundResponse(refund.Amount, refund.Status, refund.CreatedAt)).ToListAsync(cancellationToken);

        // The latest attempt counts, unless money arrived with another one.
        var onlinePayment = await db.Payments
            .Where(payment => payment.OrderId == order.Id && payment.Provider != Payment.Cash)
            .OrderByDescending(payment => payment.Status == PaymentStatus.Paid)
            .ThenByDescending(payment => payment.CreatedAt)
            .Select(payment => (PaymentStatus?)payment.Status)
            .FirstOrDefaultAsync(cancellationToken);

        return new OrderResponse(
            order.Id,
            order.Number,
            order.Status,
            order.PaymentMethod,
            [
                .. order.Items.OrderBy(item => item.Position).Select(item => new OrderItemResponse(
                    item.Id,
                    item.ProductVariantId,
                    item.Sku,
                    item.ProductName,
                    item.ProductNameAr,
                    item.VariantDescription,
                    item.VariantDescriptionAr,
                    products[item.ProductVariantId].Slug,
                    ImageResponse.From(images.BaseUrl, products[item.ProductVariantId].ImageKey),
                    item.UnitPrice,
                    item.Quantity,
                    item.DiscountAmount,
                    item.LineTotal,
                    canReturn ? returnable.Quantities[item.Id] : 0))
            ],
            new OrderAddressResponse(
                order.Address.RecipientName,
                order.Address.PhoneNumber,
                order.Address.GovernorateName,
                order.Address.GovernorateNameAr,
                order.Address.City,
                order.Address.Street,
                order.Address.BuildingNumber,
                order.Address.AdditionalDetails),
            order.CouponCode,
            order.Subtotal,
            order.DiscountTotal,
            order.ShippingFee,
            order.TaxTotal,
            order.GrandTotal,
            order.CreatedAt,
            [.. order.History.OrderBy(step => step.CreatedAt).Select(step => new OrderStepResponse(step.NewStatus, step.CreatedAt))],
            order.Shipment is { } shipment ? new ShipmentResponse(shipment.CarrierName, shipment.TrackingNumber) : null,
            order.CanBeCancelledByCustomer,
            order.IsWaitingForPayment ? order.ReservationExpiresAt : null,
            onlinePayment,
            canReturn && returnable.Quantities.Values.Any(quantity => quantity > 0) ? returnable.Until : null,
            refunds);
    }
}
