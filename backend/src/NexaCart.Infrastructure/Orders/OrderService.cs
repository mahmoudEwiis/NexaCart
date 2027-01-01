using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Auth;
using NexaCart.Application.Carts;
using NexaCart.Application.Catalog;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Coupons;
using NexaCart.Application.Inventory;
using NexaCart.Application.Orders;
using NexaCart.Application.Settings;
using NexaCart.Domain.Coupons;
using NexaCart.Domain.Orders;
using NexaCart.Domain.Shipping;
using NexaCart.Infrastructure.Carts;
using NexaCart.Infrastructure.Coupons;
using NexaCart.Infrastructure.Payments;
using NexaCart.Infrastructure.Persistence;
using NexaCart.Infrastructure.Persistence.Configurations;

namespace NexaCart.Infrastructure.Orders;

internal sealed class OrderService(
    ApplicationDbContext db,
    ICartService carts,
    IOrderStock stock,
    CouponLedger coupons,
    OrderEffects effects,
    IStoreSettingsService settings,
    PaymentGateways gateways,
    OrderReader reader,
    TimeProvider clock) : IOrderService
{
    /// <summary>Two orders of one day rarely get the same number, so a second attempt is almost always enough.</summary>
    private const int MaxAttempts = 5;

    public async Task<OrderPreviewResponse> PreviewAsync(
        Guid userId, Guid addressId, CancellationToken cancellationToken)
    {
        var address = await FindAddressAsync(userId, addressId, cancellationToken);
        var cart = await GetCartAsync(userId, cancellationToken);
        // A coupon with a problem changes nothing here. The cart says what is wrong with it.
        var coupon = cart.Coupon is { } applied
            ? new CouponResult(applied.Problem, applied.Discount, applied.FreeShipping)
            : null;
        var price = await CalculateAsync(cart, address, coupon, cancellationToken);
        return new OrderPreviewResponse(
            cart,
            cart.CanCheckout ? price : null,
            gateways.Active is null || price.GrandTotal == 0
                ? [PaymentMethod.CashOnDelivery]
                : [PaymentMethod.CashOnDelivery, PaymentMethod.Online]);
    }

    public async Task<PlacedOrder> PlaceAsync(
        Guid userId, Guid idempotencyKey, PlaceOrderRequest request, CancellationToken cancellationToken)
    {
        // An order that waits for a payment nobody can make would keep its stock forever.
        if (request.PaymentMethod == PaymentMethod.Online && gateways.Active is null)
        {
            throw OrderErrors.PaymentMethodUnavailable();
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var (id, isNew) = await db.InTransactionAsync(
                    ct => PlaceOnceAsync(userId, idempotencyKey, request, ct), cancellationToken);
                return new PlacedOrder(await GetAsync(userId, id, cancellationToken), isNew);
            }
            catch (DbUpdateException exception)
                when (attempt < MaxAttempts && exception.IsDuplicateIn(OrderConfiguration.NumberIndex))
            {
                // Nothing was saved, so start again with another number.
            }
        }
    }

    public async Task<PagedResult<OrderSummary>> GetAllAsync(
        Guid userId, MyOrdersQuery query, CancellationToken cancellationToken)
    {
        var orders = Of(userId);
        var totalCount = await orders.CountAsync(cancellationToken);
        var page = await orders
            .OrderByDescending(order => order.CreatedAt)
            .ThenByDescending(order => order.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(order => new OrderSummary(
                order.Id,
                order.Number,
                order.Status,
                order.PaymentMethod,
                order.Items.Sum(item => item.Quantity),
                order.GrandTotal,
                order.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PagedResult<OrderSummary>(page, query.Page, query.PageSize, totalCount);
    }

    public async Task<OrderResponse> GetAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        var order = await OrderReader.FindAsync(Of(userId), id, cancellationToken);
        return await reader.ToResponseAsync(order, cancellationToken);
    }

    public async Task<OrderResponse> CancelAsync(
        Guid userId, Guid id, CancelOrderRequest request, CancellationToken cancellationToken)
    {
        try
        {
            await db.InTransactionAsync(async ct =>
            {
                var order = await Of(userId).SingleOrDefaultAsync(stored => stored.Id == id, ct)
                    ?? throw OrderErrors.NotFound();
                var reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
                var effect = order.ChangeStatus(
                    OrderStatus.Cancelled, OrderActor.Customer, userId, reason, clock.GetUtcNow());

                // Locks the order, so an employee can't ship it at the same moment.
                await db.SaveChangesAsync(ct);
                await effects.ApplyAsync(order, effect, ct);
                return id;
            }, cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw OrderErrors.Changed(exception);
        }

        return await GetAsync(userId, id, cancellationToken);
    }

    public async Task<CartMergeResponse> ReorderAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        var order = await OrderReader.FindAsync(Of(userId), id, cancellationToken);
        return await carts.AddAllAsync(
            userId,
            [.. order.Items.OrderBy(item => item.Position).Select(item => new AddCartItemRequest(item.ProductVariantId, item.Quantity))],
            cancellationToken);
    }

    private async Task<(Guid Id, bool IsNew)> PlaceOnceAsync(
        Guid userId, Guid idempotencyKey, PlaceOrderRequest request, CancellationToken cancellationToken)
    {
        // The cart can't change while it is being ordered, and two clicks come here one after the other.
        await db.LockAsync(CartService.LockName(userId), cancellationToken);
        var existingId = await Of(userId)
            .Where(order => order.IdempotencyKey == idempotencyKey)
            .Select(order => (Guid?)order.Id)
            .SingleOrDefaultAsync(cancellationToken);
        if (existingId is { } id)
        {
            return (id, false);
        }

        // The access token outlives a deactivated account by some minutes, which must not be enough for an order.
        if (!await db.Users.AnyAsync(user => user.Id == userId && user.IsActive, cancellationToken))
        {
            throw AuthErrors.SessionEnded();
        }

        var cart = await GetCartAsync(userId, cancellationToken);
        var address = await FindAddressAsync(userId, request.AddressId, cancellationToken);
        if (!cart.CanCheckout)
        {
            throw OrderErrors.CartHasProblems(cart.Items.Where(item => item.Problem is not null).Select(item => item.Sku));
        }

        // Not from the cart, which doesn't say how much of the discount each item gets.
        var applied = cart.Coupon is null
            ? null
            : await coupons.ApplyAsync(cart.Coupon.Code, userId, cart.Items, cancellationToken);
        if (applied?.Result.Problem is { } problem)
        {
            throw CouponErrors.NotUsable(problem);
        }

        var price = await CalculateAsync(cart, address, applied?.Result, cancellationToken);
        if (price.GrandTotal != request.ExpectedTotal)
        {
            throw OrderErrors.TotalChanged();
        }

        var isOnline = request.PaymentMethod == PaymentMethod.Online;
        if (isOnline && price.GrandTotal == 0)
        {
            throw OrderErrors.NothingToPay();
        }

        var paymentWindow = TimeSpan.FromMinutes((await settings.GetAsync(cancellationToken)).PaymentWindowMinutes);
        var now = clock.GetUtcNow();
        var order = Order.Place(
            new OrderDetails(
                OrderNumber.New(now),
                idempotencyKey,
                userId,
                request.PaymentMethod,
                Copy(address),
                [.. cart.Items.Select((item, index) => Copy(item, applied?.Shares[index] ?? 0))],
                applied?.Coupon!.Code,
                isOnline ? now + paymentWindow : null),
            price,
            now);
        db.Orders.Add(order);
        await db.SaveChangesAsync(cancellationToken);

        // Checks the stock again, because other customers may have been faster.
        await stock.ReserveAsync(
            order.Id,
            [.. order.Items.Select(item => new OrderStockItem(item.ProductVariantId, item.Quantity))],
            cancellationToken);
        if (applied is not null)
        {
            // Last, because every other order with this coupon waits from here on.
            await coupons.RedeemAsync(
                applied.Coupon!, userId, order.Id, price.DiscountTotal, cancellationToken);
        }

        await db.Carts.Where(stored => stored.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        return (order.Id, true);
    }

    private IQueryable<Order> Of(Guid userId) => db.Orders.Where(order => order.UserId == userId);

    private async Task<CartResponse> GetCartAsync(Guid userId, CancellationToken cancellationToken)
    {
        var cart = await carts.GetAsync(new CartOwner(userId, GuestToken: null), cancellationToken);
        return cart.Items.Count > 0 ? cart : throw OrderErrors.CartEmpty();
    }

    private async Task<Address> FindAddressAsync(Guid userId, Guid id, CancellationToken cancellationToken) =>
        await db.Addresses.AsNoTracking()
            .Include(address => address.Governorate)
            .SingleOrDefaultAsync(address => address.Id == id && address.UserId == userId, cancellationToken)
            ?? throw OrderErrors.UnknownAddress();

    private async Task<OrderPrice> CalculateAsync(
        CartResponse cart, Address address, CouponResult? coupon, CancellationToken cancellationToken)
    {
        var shippingPrice = await db.ShippingRates
            .Where(rate => rate.GovernorateId == address.GovernorateId)
            .Select(rate => (decimal?)rate.Price)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw OrderErrors.NoDelivery();
        var rules = await settings.GetAsync(cancellationToken);
        return OrderPrice.Calculate(
            [.. cart.Items.Select(item => new OrderLine(item.Price, item.Quantity))],
            shippingPrice,
            rules.FreeShippingThreshold,
            rules.TaxRate,
            coupon?.Discount ?? 0,
            coupon?.FreeShipping ?? false);
    }

    private static OrderAddress Copy(Address address) => new()
    {
        RecipientName = address.RecipientName,
        PhoneNumber = address.PhoneNumber,
        GovernorateName = address.Governorate!.NameEn,
        GovernorateNameAr = address.Governorate.NameAr,
        City = address.City,
        Street = address.Street,
        BuildingNumber = address.BuildingNumber,
        AdditionalDetails = address.AdditionalDetails
    };

    private static OrderItem Copy(CartItemResponse item, decimal discount) => new()
    {
        ProductVariantId = item.VariantId,
        Sku = item.Sku,
        ProductName = item.Product.Name,
        ProductNameAr = item.Product.NameAr,
        VariantDescription = Describe(
            item.Attributes, ", ", attribute => $"{attribute.Name}: {attribute.Value}"),
        VariantDescriptionAr = Describe(
            item.Attributes,
            "، ",
            attribute => $"{attribute.NameAr ?? attribute.Name}: {attribute.ValueAr ?? attribute.Value}"),
        UnitPrice = item.Price,
        Quantity = item.Quantity,
        DiscountAmount = discount
    };

    private static string? Describe(
        IReadOnlyList<VariantAttributeResponse> attributes,
        string separator,
        Func<VariantAttributeResponse, string> describe) =>
        attributes.Count == 0 ? null : string.Join(separator, attributes.Select(describe));
}
