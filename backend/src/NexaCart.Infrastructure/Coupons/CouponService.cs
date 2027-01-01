using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Auditing;
using NexaCart.Application.Catalog;
using NexaCart.Application.Common.Models;
using NexaCart.Application.Coupons;
using NexaCart.Domain.Coupons;
using NexaCart.Infrastructure.Persistence;
using NexaCart.Infrastructure.Persistence.Configurations;

namespace NexaCart.Infrastructure.Coupons;

internal sealed class CouponService(ApplicationDbContext db, IAuditLog audit, TimeProvider clock) : ICouponService
{
    public async Task<PagedResult<CouponSummary>> GetAllAsync(CouponsQuery query, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var coupons = Search(query.Search);
        if (query.State is { } state)
        {
            coupons = coupons.Where(IsIn(state, now));
        }

        var totalCount = await coupons.CountAsync(cancellationToken);
        var page = await coupons
            .AsNoTracking()
            .OrderByDescending(coupon => coupon.CreatedAt)
            .ThenByDescending(coupon => coupon.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(coupon => new
            {
                Coupon = coupon,
                IsRestricted = coupon.Products.Any() || coupon.Categories.Any()
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<CouponSummary>(
            [
                .. page.Select(row => new CouponSummary(
                    row.Coupon.Id,
                    row.Coupon.Code,
                    row.Coupon.StateAt(now),
                    row.Coupon.DiscountType,
                    row.Coupon.DiscountValue,
                    row.Coupon.MinimumOrderAmount,
                    row.Coupon.MaximumDiscountAmount,
                    row.Coupon.StartsAt,
                    row.Coupon.EndsAt,
                    row.Coupon.TotalUsageLimit,
                    row.Coupon.PerCustomerUsageLimit,
                    row.Coupon.UsedCount,
                    row.IsRestricted))
            ],
            query.Page,
            query.PageSize,
            totalCount);
    }

    public async Task<IReadOnlyDictionary<CouponState, int>> CountAsync(
        CouponCountsQuery query, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        Dictionary<CouponState, int> counts = [];
        foreach (var state in Enum.GetValues<CouponState>())
        {
            counts[state] = await Search(query.Search).CountAsync(IsIn(state, now), cancellationToken);
        }

        return counts;
    }

    public async Task<CouponResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var coupon = await db.Coupons.AsNoTracking().SingleOrDefaultAsync(coupon => coupon.Id == id, cancellationToken)
            ?? throw CouponErrors.NotFound();
        var products = await db.Products
            .Where(product => db.CouponProducts.Any(link => link.CouponId == id && link.ProductId == product.Id))
            .OrderBy(product => product.Name)
            .Select(product => new CatalogLink(product.Id, product.Name, product.NameAr, product.Slug))
            .ToListAsync(cancellationToken);
        var categories = await db.Categories
            .Where(category => db.CouponCategories.Any(link => link.CouponId == id && link.CategoryId == category.Id))
            .OrderBy(category => category.Name)
            .Select(category => new CatalogLink(category.Id, category.Name, category.NameAr, category.Slug))
            .ToListAsync(cancellationToken);

        return new CouponResponse(
            coupon.Id,
            coupon.Code,
            coupon.StateAt(clock.GetUtcNow()),
            coupon.DiscountType,
            coupon.DiscountValue,
            coupon.MinimumOrderAmount,
            coupon.MaximumDiscountAmount,
            coupon.StartsAt,
            coupon.EndsAt,
            coupon.TotalUsageLimit,
            coupon.PerCustomerUsageLimit,
            coupon.UsedCount,
            coupon.IsActive,
            products,
            categories,
            coupon.CreatedAt,
            coupon.UpdatedAt);
    }

    public async Task<PagedResult<CouponUsageResponse>> GetUsagesAsync(
        Guid id, CouponUsagesQuery query, CancellationToken cancellationToken)
    {
        if (!await db.Coupons.AnyAsync(coupon => coupon.Id == id, cancellationToken))
        {
            throw CouponErrors.NotFound();
        }

        var usages = db.CouponUsages.Where(usage => usage.CouponId == id);
        var totalCount = await usages.CountAsync(cancellationToken);
        var page = await (
            from usage in usages
            join order in db.Orders on usage.OrderId equals order.Id
            join customer in db.Users on usage.UserId equals customer.Id
            orderby usage.UsedAt descending, usage.Id
            select new CouponUsageResponse(
                order.Id, order.Number, customer.FullName, usage.DiscountAmount, order.GrandTotal, usage.UsedAt))
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<CouponUsageResponse>(page, query.Page, query.PageSize, totalCount);
    }

    public async Task<CouponResponse> CreateAsync(CouponRequest request, CancellationToken cancellationToken)
    {
        var id = await SaveAsync(async ct =>
        {
            var coupon = new Coupon { Code = request.Code };
            await ApplyAsync(request, coupon, ct);
            db.Coupons.Add(coupon);
            audit.Record(AuditActions.CouponCreated, "Coupon", coupon.Id, Describe(coupon));
            await db.SaveChangesAsync(ct);
            return coupon.Id;
        }, cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<CouponResponse> UpdateAsync(
        Guid id, CouponRequest request, CancellationToken cancellationToken)
    {
        await SaveAsync(async ct =>
        {
            var coupon = await db.Coupons
                .Include(coupon => coupon.Products)
                .Include(coupon => coupon.Categories)
                .AsSplitQuery()
                .SingleOrDefaultAsync(coupon => coupon.Id == id, ct)
                ?? throw CouponErrors.NotFound();
            var before = Describe(coupon);
            await ApplyAsync(request, coupon, ct);
            audit.Record(
                AuditActions.CouponChanged, "Coupon", id, new { Before = before, After = Describe(coupon) });
            return await db.SaveChangesAsync(ct);
        }, cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<CouponResponse> SetStatusAsync(
        Guid id, CouponStatusRequest request, CancellationToken cancellationToken)
    {
        await SaveAsync(async ct =>
        {
            var coupon = await db.Coupons.SingleOrDefaultAsync(coupon => coupon.Id == id, ct)
                ?? throw CouponErrors.NotFound();
            var isActive = request.IsActive!.Value;
            if (coupon.IsActive != isActive)
            {
                audit.Record(AuditActions.CouponChanged, "Coupon", id, new
                {
                    Before = new { coupon.Code, coupon.IsActive },
                    After = new { coupon.Code, IsActive = isActive }
                });
                coupon.IsActive = isActive;
            }

            return await db.SaveChangesAsync(ct);
        }, cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken) => SaveAsync(async ct =>
    {
        var coupon = await db.Coupons
            .Include(coupon => coupon.Products)
            .Include(coupon => coupon.Categories)
            .AsSplitQuery()
            .SingleOrDefaultAsync(coupon => coupon.Id == id, ct)
            ?? throw CouponErrors.NotFound();
        if (await db.CouponUsages.AnyAsync(usage => usage.CouponId == id, ct))
        {
            throw CouponErrors.HasOrders();
        }

        audit.Record(AuditActions.CouponDeleted, "Coupon", id, Describe(coupon));
        db.Coupons.Remove(coupon);
        return await db.SaveChangesAsync(ct);
    }, cancellationToken);

    private IQueryable<Coupon> Search(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return db.Coupons;
        }

        var search = Coupon.Normalize(text);
        return db.Coupons.Where(coupon => coupon.Code.Contains(search));
    }

    /// <summary>The same as Coupon.StateAt, for the database.</summary>
    private static Expression<Func<Coupon, bool>> IsIn(CouponState state, DateTimeOffset now) => state switch
    {
        CouponState.Inactive => coupon => !coupon.IsActive,
        CouponState.Expired => coupon => coupon.IsActive && coupon.EndsAt <= now,
        CouponState.UsedUp => coupon => coupon.IsActive
            && (coupon.EndsAt == null || coupon.EndsAt > now)
            && coupon.UsedCount >= coupon.TotalUsageLimit,
        CouponState.Scheduled => coupon => coupon.IsActive
            && (coupon.EndsAt == null || coupon.EndsAt > now)
            && (coupon.TotalUsageLimit == null || coupon.UsedCount < coupon.TotalUsageLimit)
            && coupon.StartsAt > now,
        CouponState.Active => coupon => coupon.IsActive
            && (coupon.EndsAt == null || coupon.EndsAt > now)
            && (coupon.TotalUsageLimit == null || coupon.UsedCount < coupon.TotalUsageLimit)
            && (coupon.StartsAt == null || coupon.StartsAt <= now),
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, "Unknown state.")
    };

    /// <summary>What the audit log keeps.</summary>
    private static CouponRequest Describe(Coupon coupon) => new(
        coupon.Code,
        coupon.DiscountType,
        coupon.DiscountValue,
        coupon.MinimumOrderAmount,
        coupon.MaximumDiscountAmount,
        coupon.StartsAt,
        coupon.EndsAt,
        coupon.TotalUsageLimit,
        coupon.PerCustomerUsageLimit,
        [.. coupon.Products.Select(link => link.ProductId).Order()],
        [.. coupon.Categories.Select(link => link.CategoryId).Order()],
        coupon.IsActive);

    private async Task ApplyAsync(CouponRequest request, Coupon coupon, CancellationToken cancellationToken)
    {
        coupon.Code = request.Code;
        coupon.DiscountType = request.DiscountType!.Value;
        coupon.DiscountValue = request.DiscountValue;
        coupon.MinimumOrderAmount = request.MinimumOrderAmount;
        coupon.MaximumDiscountAmount = request.MaximumDiscountAmount;
        coupon.StartsAt = request.StartsAt;
        coupon.EndsAt = request.EndsAt;
        coupon.TotalUsageLimit = request.TotalUsageLimit;
        coupon.PerCustomerUsageLimit = request.PerCustomerUsageLimit;
        coupon.IsActive = request.IsActive;

        List<Guid> productIds = [.. (request.ProductIds ?? []).Distinct()];
        if (await db.Products.CountAsync(product => productIds.Contains(product.Id), cancellationToken)
            != productIds.Count)
        {
            throw CouponErrors.UnknownProduct();
        }

        List<Guid> categoryIds = [.. (request.CategoryIds ?? []).Distinct()];
        if (await db.Categories.CountAsync(category => categoryIds.Contains(category.Id), cancellationToken)
            != categoryIds.Count)
        {
            throw CouponErrors.UnknownCategory();
        }

        coupon.Products.RemoveAll(link => !productIds.Contains(link.ProductId));
        coupon.Products.AddRange(productIds
            .Except(coupon.Products.Select(link => link.ProductId))
            .ToList()
            .ConvertAll(productId => new CouponProduct { ProductId = productId }));
        coupon.Categories.RemoveAll(link => !categoryIds.Contains(link.CategoryId));
        coupon.Categories.AddRange(categoryIds
            .Except(coupon.Categories.Select(link => link.CategoryId))
            .ToList()
            .ConvertAll(categoryId => new CouponCategory { CategoryId = categoryId }));
    }

    /// <summary>
    /// Another request can take the code, delete a product or category, or place an order, after they were checked.
    /// </summary>
    private async Task<T> SaveAsync<T>(Func<CancellationToken, Task<T>> change, CancellationToken cancellationToken)
    {
        try
        {
            return await db.InTransactionAsync(change, cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicateIn(CouponConfiguration.CodeIndex))
        {
            throw CouponErrors.CodeTaken(exception);
        }
        catch (DbUpdateException exception) when (exception.IsViolationOf(CouponProductConfiguration.ProductKey))
        {
            throw CouponErrors.UnknownProduct();
        }
        catch (DbUpdateException exception) when (exception.IsViolationOf(CouponCategoryConfiguration.CategoryKey))
        {
            throw CouponErrors.UnknownCategory();
        }
        catch (DbUpdateException exception) when (exception.IsViolationOf(CouponUsageConfiguration.CouponKey))
        {
            throw CouponErrors.HasOrders(exception);
        }
    }
}
