using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Carts;
using NexaCart.Application.Catalog;
using NexaCart.Application.Coupons;
using NexaCart.Application.Images;
using NexaCart.Application.Inventory;
using NexaCart.Domain.Carts;
using NexaCart.Infrastructure.Coupons;
using NexaCart.Infrastructure.Images;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.Infrastructure.Carts;

internal sealed class CartService(
    ApplicationDbContext db, ImageStore images, CouponLedger coupons, TimeProvider clock) : ICartService
{
    private const int TokenLength = 32;
    private const int MaxDeletedAtOnce = 100;

    /// <summary>Counts from the last change.</summary>
    private static readonly TimeSpan GuestLifetime = TimeSpan.FromDays(30);

    /// <summary>What has to be locked to change the cart of a customer.</summary>
    public static string LockName(Guid userId) => $"cart-user-{userId}";

    public async Task<CartResponse> GetAsync(CartOwner owner, CancellationToken cancellationToken)
    {
        var cart = await Of(owner).AsNoTracking().SingleOrDefaultAsync(cancellationToken);
        return await DescribeAsync(cart, cancellationToken);
    }

    public async Task<SavedCart> AddItemAsync(
        CartOwner owner, AddCartItemRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var saved = await ChangeAsync(owner, async (cart, ct) =>
            {
                var item = cart?.Items.Find(existing => existing.ProductVariantId == request.VariantId);
                var quantity = (item?.Quantity ?? 0) + request.Quantity;
                await EnsureCanBeOrderedAsync(request.VariantId, quantity, ct);

                if (item is not null)
                {
                    item.Quantity = quantity;
                    return await SaveAsync(cart!, owner.GuestToken, ct);
                }

                if (cart?.Items.Count >= CartRules.MaxItems)
                {
                    throw CartErrors.Full();
                }

                var token = owner.GuestToken;
                if (cart is null)
                {
                    // Never the token that was sent: only the server decides what opens a cart.
                    token = NewToken();
                    cart = NewCart(owner.UserId, token);
                }

                cart.Items.Add(new CartItem { ProductVariantId = request.VariantId, Quantity = quantity });
                return await SaveAsync(cart, token, ct);
            }, cancellationToken);

            if (saved.Token is not null && saved.Token.Value != owner.GuestToken)
            {
                await DeleteExpiredAsync(cancellationToken);
            }

            return saved;
        }
        catch (DbUpdateException exception) when (exception.IsForeignKeyViolation())
        {
            // An employee deleted the variant at the same moment.
            throw CartErrors.VariantUnavailable();
        }
    }

    public Task<SavedCart> UpdateItemAsync(
        CartOwner owner, Guid itemId, UpdateCartItemRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(owner, async (cart, ct) =>
        {
            var item = Find(cart, itemId);
            await EnsureCanBeOrderedAsync(item.ProductVariantId, request.Quantity, ct);
            item.Quantity = request.Quantity;
            return await SaveAsync(cart!, owner.GuestToken, ct);
        }, cancellationToken);

    public Task<SavedCart> RemoveItemAsync(CartOwner owner, Guid itemId, CancellationToken cancellationToken) =>
        ChangeAsync(owner, (cart, ct) =>
        {
            var item = Find(cart, itemId);
            cart!.Items.Remove(item);
            return SaveAsync(cart, owner.GuestToken, ct);
        }, cancellationToken);

    public Task<SavedCart> ApplyCouponAsync(
        CartOwner owner, ApplyCouponRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(owner, async (cart, ct) =>
        {
            if (cart is null || cart.Items.Count == 0)
            {
                throw CartErrors.Empty();
            }

            var items = CartResponse.Available(await DescribeItemsAsync(cart, ct));
            var (coupon, result, _) = await coupons.ApplyAsync(request.Code, cart.UserId, items, ct);
            if (coupon is null)
            {
                throw CouponErrors.UnknownCode();
            }

            if (result.Problem is { } problem)
            {
                throw CouponErrors.NotUsable(problem);
            }

            cart.CouponCode = coupon.Code;
            return await SaveAsync(cart, owner.GuestToken, ct);
        }, cancellationToken);

    public Task<SavedCart> RemoveCouponAsync(CartOwner owner, CancellationToken cancellationToken) =>
        ChangeAsync(owner, async (cart, ct) =>
        {
            if (cart is null)
            {
                return new SavedCart(CartResponse.From([]), Token: null);
            }

            cart.CouponCode = null;
            return await SaveAsync(cart, owner.GuestToken, ct);
        }, cancellationToken);

    public Task ClearAsync(CartOwner owner, CancellationToken cancellationToken) =>
        ChangeAsync(owner, async (cart, ct) =>
        {
            if (cart is not null)
            {
                db.Carts.Remove(cart);
                await db.SaveChangesAsync(ct);
            }

            return true;
        }, cancellationToken);

    public Task<CartMergeResponse> MergeAsync(
        Guid userId, string? guestToken, CancellationToken cancellationToken)
    {
        var customer = new CartOwner(userId, GuestToken: null);
        // The customer's cart is always locked first, so two merges can't wait for each other.
        return ChangeAsync(customer, async (cart, ct) =>
        {
            var guest = new CartOwner(UserId: null, guestToken);
            await LockAsync(guest, ct);
            if (await Of(guest).SingleOrDefaultAsync(ct) is not { } guestCart)
            {
                return new CartMergeResponse(await DescribeAsync(cart, ct), []);
            }

            cart ??= NewCart(userId, token: null);
            var changes = await MergeAllAsync([.. guestCart.Items.OrderBy(item => item.CreatedAt)], cart, ct);
            cart.CouponCode ??= guestCart.CouponCode;
            db.Carts.Remove(guestCart);
            var saved = await SaveAsync(cart, token: null, ct);
            return new CartMergeResponse(saved.Cart, changes);
        }, cancellationToken);
    }

    public Task<CartMergeResponse> AddAllAsync(
        Guid userId, IReadOnlyCollection<AddCartItemRequest> items, CancellationToken cancellationToken) =>
        ChangeAsync(new CartOwner(userId, GuestToken: null), async (cart, ct) =>
        {
            cart ??= NewCart(userId, token: null);
            var changes = await MergeAllAsync(
                [.. items.Select(item => new CartItem { ProductVariantId = item.VariantId, Quantity = item.Quantity })],
                cart,
                ct);
            var saved = await SaveAsync(cart, token: null, ct);
            return new CartMergeResponse(saved.Cart, changes);
        }, cancellationToken);

    private async Task<List<CartMergeChange>> MergeAllAsync(
        IReadOnlyCollection<CartItem> items, Cart cart, CancellationToken cancellationToken)
    {
        List<CartMergeChange> changes = [];
        var variants = await GetVariantsAsync(items, cancellationToken);
        foreach (var item in items)
        {
            if (variants.TryGetValue(item.ProductVariantId, out var variant)
                && Merge(item, cart, variant) is { } change)
            {
                changes.Add(change);
            }
        }

        return changes;
    }

    /// <summary>Returns what the customer has to know, or null when everything fitted.</summary>
    private static CartMergeChange? Merge(CartItem added, Cart cart, CartVariant variant)
    {
        var own = cart.Items.Find(item => item.ProductVariantId == variant.Id);
        var requested = added.Quantity + (own?.Quantity ?? 0);

        if (variant.MaxQuantity == 0)
        {
            // What the customer had stays, and the cart shows what is wrong with it.
            return Change(
                own?.Quantity ?? 0, variant.IsForSale ? CartMergeReason.OutOfStock : CartMergeReason.Unavailable);
        }

        if (own is null && cart.Items.Count >= CartRules.MaxItems)
        {
            return Change(0, CartMergeReason.CartFull);
        }

        var quantity = Math.Min(requested, variant.MaxQuantity);
        if (own is null)
        {
            cart.Items.Add(new CartItem { ProductVariantId = variant.Id, Quantity = quantity });
        }
        else
        {
            own.Quantity = quantity;
        }

        return quantity == requested ? null : Change(
            quantity,
            quantity == CartRules.MaxQuantity ? CartMergeReason.QuantityLimit : CartMergeReason.NotEnoughStock);

        CartMergeChange Change(int result, CartMergeReason reason) => new(
            variant.Id, variant.Sku, variant.Product, variant.Attributes, requested, result, reason);
    }

    private static CartItem Find(Cart? cart, Guid itemId) =>
        cart?.Items.Find(item => item.Id == itemId) ?? throw CartErrors.ItemNotFound();

    private async Task EnsureCanBeOrderedAsync(Guid variantId, int quantity, CancellationToken cancellationToken)
    {
        var variant = await Variants([variantId]).SingleOrDefaultAsync(cancellationToken);
        if (variant is not { IsForSale: true })
        {
            throw CartErrors.VariantUnavailable();
        }

        if (quantity > CartRules.MaxQuantity)
        {
            throw CartErrors.QuantityLimit();
        }

        if (quantity > variant.MaxQuantity)
        {
            throw InventoryErrors.InsufficientStock([variant.Sku]);
        }
    }

    /// <summary>
    /// Runs the changes to one cart one after the other. Otherwise two clicks at the same moment could make two
    /// carts, or put more in one than there is.
    /// </summary>
    private Task<T> ChangeAsync<T>(
        CartOwner owner, Func<Cart?, CancellationToken, Task<T>> change, CancellationToken cancellationToken) =>
        db.InTransactionAsync(async ct =>
        {
            await LockAsync(owner, ct);
            return await change(await Of(owner).SingleOrDefaultAsync(ct), ct);
        }, cancellationToken);

    private Task LockAsync(CartOwner owner, CancellationToken cancellationToken) => owner switch
    {
        { UserId: { } userId } => db.LockAsync(LockName(userId), cancellationToken),
        { GuestToken: { } token } => db.LockAsync($"cart-guest-{Hash(token)}", cancellationToken),
        _ => Task.CompletedTask
    };

    private IQueryable<Cart> Of(CartOwner owner)
    {
        var carts = db.Carts.Include(cart => cart.Items);
        if (owner.UserId is { } userId)
        {
            return carts.Where(cart => cart.UserId == userId);
        }

        var hash = owner.GuestToken is null ? "" : Hash(owner.GuestToken);
        var now = clock.GetUtcNow();
        return carts.Where(cart => cart.GuestTokenHash == hash && cart.ExpiresAt > now);
    }

    private Cart NewCart(Guid? userId, string? token)
    {
        var cart = new Cart { UserId = userId, GuestTokenHash = userId is null ? Hash(token!) : null };
        db.Carts.Add(cart);
        return cart;
    }

    private async Task<SavedCart> SaveAsync(Cart cart, string? token, CancellationToken cancellationToken)
    {
        GuestToken? guestToken = null;
        if (cart.UserId is null)
        {
            cart.ExpiresAt = clock.GetUtcNow() + GuestLifetime;
            guestToken = new GuestToken(token!, cart.ExpiresAt.Value);
        }

        var entry = db.Entry(cart);
        if (entry.State == EntityState.Unchanged)
        {
            // The items are part of the cart, so it changed too.
            entry.State = EntityState.Modified;
        }

        await db.SaveChangesAsync(cancellationToken);
        return new SavedCart(await DescribeAsync(cart, cancellationToken), guestToken);
    }

    /// <summary>Keeps the carts of guests who never came back from piling up.</summary>
    private Task<int> DeleteExpiredAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        return db.Carts
            .Where(cart => cart.ExpiresAt <= now)
            .OrderBy(cart => cart.ExpiresAt)
            .Take(MaxDeletedAtOnce)
            .ExecuteDeleteAsync(cancellationToken);
    }

    private async Task<CartResponse> DescribeAsync(Cart? cart, CancellationToken cancellationToken)
    {
        if (cart is null || cart.Items.Count == 0)
        {
            return CartResponse.From([]);
        }

        var items = await DescribeItemsAsync(cart, cancellationToken);
        if (cart.CouponCode is not { } code)
        {
            return CartResponse.From(items);
        }

        var (_, result, _) = await coupons.ApplyAsync(
            code, cart.UserId, CartResponse.Available(items), cancellationToken);
        return CartResponse.From(
            items, new CartCouponResponse(code, result.Problem, result.Discount, result.FreeShipping));
    }

    private async Task<List<CartItemResponse>> DescribeItemsAsync(Cart cart, CancellationToken cancellationToken)
    {
        var variants = await GetVariantsAsync(cart.Items, cancellationToken);
        return
        [
            .. cart.Items
                .Where(item => variants.ContainsKey(item.ProductVariantId))
                .OrderBy(item => item.CreatedAt)
                // Those of an order that is bought again are added at the same moment.
                .ThenBy(item => variants[item.ProductVariantId].Sku, StringComparer.Ordinal)
                .Select(item => ToResponse(item, variants[item.ProductVariantId]))
        ];
    }

    private static CartItemResponse ToResponse(CartItem item, CartVariant variant) => new(
        item.Id,
        variant.Id,
        variant.Sku,
        variant.Product,
        variant.Image,
        variant.Attributes,
        variant.Price,
        variant.CompareAtPrice,
        item.Quantity,
        variant.MaxQuantity,
        variant.Price * item.Quantity,
        !variant.IsForSale ? CartItemProblem.Unavailable
        : variant.MaxQuantity == 0 ? CartItemProblem.OutOfStock
        : item.Quantity > variant.MaxQuantity ? CartItemProblem.NotEnoughStock
        : null);

    private Task<Dictionary<Guid, CartVariant>> GetVariantsAsync(
        IEnumerable<CartItem> items, CancellationToken cancellationToken) =>
        Variants([.. items.Select(item => item.ProductVariantId)])
            .ToDictionaryAsync(variant => variant.Id, cancellationToken);

    private IQueryable<CartVariant> Variants(List<Guid> ids)
    {
        var baseUrl = images.BaseUrl;
        return
            from variant in db.ProductVariants.AsNoTracking()
            where ids.Contains(variant.Id)
            join product in db.Products on variant.ProductId equals product.Id
            select new CartVariant(
                variant.Id,
                variant.Sku,
                new CatalogLink(product.Id, product.Name, product.NameAr, product.Slug),
                ImageResponse.From(
                    baseUrl,
                    product.Images.Where(image => image.IsPrimary).Select(image => image.ImageKey).FirstOrDefault()),
                variant.AttributeValues
                    .Join(
                        db.ProductAttributes,
                        value => value.AttributeId,
                        attribute => attribute.Id,
                        (value, attribute) => new { value, attribute })
                    .OrderBy(pair => pair.attribute.Name)
                    .Select(pair => new VariantAttributeResponse(
                        pair.attribute.Id,
                        pair.attribute.Name,
                        pair.attribute.NameAr,
                        pair.value.Value,
                        pair.value.ValueAr))
                    .ToList(),
                variant.Price,
                variant.CompareAtPrice,
                product.IsActive && product.IsPublished && variant.IsActive,
                variant.Stock!.OnHandQuantity - variant.Stock.ReservedQuantity);
    }

    private static string NewToken() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenLength));

    /// <summary>Whoever reads the database can't open the carts with it.</summary>
    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    /// <summary>What a cart has to know about a variant right now.</summary>
    private sealed record CartVariant(
        Guid Id,
        string Sku,
        CatalogLink Product,
        ImageResponse? Image,
        IReadOnlyList<VariantAttributeResponse> Attributes,
        decimal Price,
        decimal? CompareAtPrice,
        bool IsForSale,
        int Available)
    {
        /// <summary>The highest quantity that one customer can order.</summary>
        public int MaxQuantity => IsForSale ? Math.Clamp(Available, 0, CartRules.MaxQuantity) : 0;
    }
}
