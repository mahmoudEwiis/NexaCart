using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

/// <summary>Coupons in the cart, at the checkout and after a cancellation. A piece costs 100, the delivery 60.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class CouponOrderTests(ApiFactory factory) : OrderTestBase(factory)
{
    private const string Coupons = "/api/v1/admin/coupons";

    [Fact]
    public async Task Coupon_is_checked_applied_and_removed()
    {
        var customer = await NewCustomerAsync();
        var (_, code) = await AddCouponAsync(new { discountType = "Percentage", discountValue = 10, minimumOrderAmount = 200 });
        AssertError(await ApplyAsync(customer, code), HttpStatusCode.UnprocessableEntity, "cart_empty");

        await AddToCartAsync(customer, await AddForSaleAsync(stock: 9));
        AssertError(await ApplyAsync(customer, "NO-SUCH-CODE"), HttpStatusCode.UnprocessableEntity, "coupon_not_found");
        AssertError(await ApplyAsync(customer, " "), HttpStatusCode.BadRequest, "validation_failed");
        AssertError(await ApplyAsync(customer, code), HttpStatusCode.UnprocessableEntity, "coupon_minimum");
        Assert.Equal(JsonValueKind.Null, (await GetCartAsync(customer)).GetProperty("coupon").ValueKind);

        await AddToCartAsync(customer, await AddForSaleAsync(stock: 9), 2);
        var applied = await ApplyAsync(customer, $" {code.ToLowerInvariant()} ");
        Assert.Equal(HttpStatusCode.OK, applied.Status);
        Assert.Equal(300, applied.Data.GetProperty("subtotal").GetDecimal());
        Assert.Equal((code, null, 30m, false), CouponOf(applied.Data));

        // A code that doesn't work leaves the one that does.
        await ApplyAsync(customer, "NO-SUCH-CODE");
        Assert.Equal((code, null, 30m, false), CouponOf(await GetCartAsync(customer)));

        var removed = await SendToAsync(HttpMethod.Delete, $"{Cart}/coupon", customer.Token);
        Assert.Equal(JsonValueKind.Null, removed.Data.GetProperty("coupon").ValueKind);
        Assert.Equal(360, await TotalAsync(customer));
    }

    [Fact]
    public async Task Order_keeps_the_discount_and_its_parts()
    {
        var customer = await NewCustomerAsync();
        var (couponId, code) = await AddCouponAsync(new { discountType = "FixedAmount", discountValue = 50 });
        foreach (var quantity in new[] { 1, 1, 1 })
        {
            await AddToCartAsync(customer, await AddForSaleAsync(stock: 9), quantity);
        }

        await ApplyAsync(customer, code);
        var price = (await PreviewAsync(customer)).Data.GetProperty("price");
        Assert.Equal((300, 60, 38.07m, 310), Amounts(price));
        Assert.Equal(50, price.GetProperty("discountTotal").GetDecimal());

        AssertError(await PlaceAsync(customer, 360), HttpStatusCode.Conflict, "total_changed");
        var key = Guid.NewGuid();
        var placed = await PlaceAsync(customer, 310, key);
        Assert.Equal(HttpStatusCode.Created, placed.Status);
        // Sending it again doesn't count twice.
        Assert.Equal(Id(placed.Data), Id((await PlaceAsync(customer, 310, key)).Data));

        // The coupon may change afterwards. The order doesn't.
        await SendToAsync(
            HttpMethod.Put, $"{Coupons}/{couponId}", Token, new { code = NewCode(), discountType = "FreeShipping" });
        var order = (await GetAsync($"{Orders}/{Id(placed.Data)}", customer.Token)).Data;
        Assert.Equal((300, 60, 38.07m, 310), Amounts(order));
        Assert.Equal(code, order.GetProperty("couponCode").GetString());
        Assert.Equal(50, order.GetProperty("discountTotal").GetDecimal());
        Assert.Equal(
            [16.67m, 16.66m, 16.67m],
            order.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("discountAmount").GetDecimal()));

        await AssertUsedAsync(couponId, Id(order));
        var usage = Assert.Single(await GetUsagesAsync(couponId));
        Assert.Equal(50, usage.GetProperty("discountAmount").GetDecimal());
        Assert.Equal(310, usage.GetProperty("grandTotal").GetDecimal());
        AssertError(
            await GetAsync($"{Coupons}/{Guid.NewGuid()}/usages", Token), HttpStatusCode.NotFound, "coupon_not_found");
        AssertError(
            await GetAsync($"{Coupons}/{couponId}/usages", customer.Token), HttpStatusCode.Forbidden, "forbidden");
    }

    [Fact]
    public async Task Last_use_goes_to_one_of_ten_customers()
    {
        var variantId = await AddForSaleAsync(stock: 50);
        var (couponId, code) = await AddCouponAsync(
            new { discountType = "Percentage", discountValue = 50, totalUsageLimit = 1 });
        List<Customer> customers = [];
        for (var number = 0; number < 10; number++)
        {
            var customer = await NewCustomerAsync();
            await AddToCartAsync(customer, variantId);
            Assert.Equal(HttpStatusCode.OK, (await ApplyAsync(customer, code)).Status);
            customers.Add(customer);
        }

        var results = await Task.WhenAll(customers.Select(customer => PlaceAsync(customer, 110)));

        var winner = Assert.Single(results, result => result.Status == HttpStatusCode.Created);
        Assert.All(
            results.Where(result => result != winner),
            result => AssertError(result, HttpStatusCode.UnprocessableEntity, "coupon_used_up"));
        await AssertUsedAsync(couponId, Id(winner.Data));
        // The others got nothing, and lost nothing.
        await AssertStockAsync(variantId, onHand: 50, reserved: 1);
        var loser = customers[Array.FindIndex(results, result => result != winner)];
        Assert.Equal((code, "UsedUp", 0m, false), CouponOf(await GetCartAsync(loser)));
        Assert.Equal(160, await TotalAsync(loser));

        // Nobody pays more than expected without noticing. The coupon has to go first.
        AssertError(await PlaceAsync(loser, 160), HttpStatusCode.UnprocessableEntity, "coupon_used_up");
        await SendToAsync(HttpMethod.Delete, $"{Cart}/coupon", loser.Token);
        Assert.Equal(HttpStatusCode.Created, (await PlaceAsync(loser, 160)).Status);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cancelled_order_gives_the_use_back_once(bool byEmployee)
    {
        var variantId = await AddForSaleAsync(stock: 9);
        var (couponId, code) = await AddCouponAsync(new
        {
            discountType = "FixedAmount",
            discountValue = 40,
            totalUsageLimit = 2,
            perCustomerUsageLimit = 1
        });
        var customer = await NewCustomerAsync();
        var other = await NewCustomerAsync();
        var kept = await OrderWithAsync(other, variantId, code);
        var cancelled = await OrderWithAsync(customer, variantId, code);
        await AssertUsedAsync(couponId, kept, cancelled);

        await AddToCartAsync(customer, variantId);
        AssertError(await ApplyAsync(customer, code), HttpStatusCode.UnprocessableEntity, "coupon_used_up");

        var version = (await GetAsync($"/api/v1/admin/orders/{cancelled}", Token)).Data.GetProperty("version").GetString();
        Task<AuthResult> CancelAsync() => byEmployee
            ? SendToAsync(
                HttpMethod.Patch,
                $"/api/v1/admin/orders/{cancelled}/status",
                Token,
                new { status = "Cancelled", note = "Out of town", version })
            : SendToAsync(HttpMethod.Post, $"{Orders}/{cancelled}/cancel", customer.Token, new { });
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => CancelAsync()));

        Assert.Single(results, result => result.Status == HttpStatusCode.OK);
        await AssertUsedAsync(couponId, kept);
        // The other order still has it.
        AssertError(
            await SendToAsync(HttpMethod.Delete, $"{Coupons}/{couponId}", Token),
            HttpStatusCode.Conflict,
            "coupon_has_orders");
        // The order still says what it had.
        var order = (await GetAsync($"{Orders}/{cancelled}", customer.Token)).Data;
        Assert.Equal(code, order.GetProperty("couponCode").GetString());

        Assert.Equal(HttpStatusCode.OK, (await ApplyAsync(customer, code)).Status);
        Assert.Equal(HttpStatusCode.Created, (await PlaceAsync(customer, 120)).Status);
    }

    [Fact]
    public async Task Cart_explains_a_coupon_that_was_deleted()
    {
        var variantId = await AddForSaleAsync(stock: 9);
        var (couponId, code) = await AddCouponAsync(new { discountType = "FixedAmount", discountValue = 40 });
        var customer = await NewCustomerAsync();
        await AddToCartAsync(customer, variantId);
        Assert.Equal(HttpStatusCode.OK, (await ApplyAsync(customer, code)).Status);

        var deleted = await SendToAsync(HttpMethod.Delete, $"{Coupons}/{couponId}", Token);

        Assert.Equal(HttpStatusCode.NoContent, deleted.Status);
        Assert.Equal((code, "Inactive", 0m, false), CouponOf(await GetCartAsync(customer)));
    }

    [Fact]
    public async Task Customer_limit_also_holds_at_the_checkout()
    {
        var variantId = await AddForSaleAsync(stock: 9);
        var (couponId, code) = await AddCouponAsync(
            new { discountType = "FixedAmount", discountValue = 40, perCustomerUsageLimit = 1 });
        var customer = await NewCustomerAsync();
        var first = await OrderWithAsync(customer, variantId, code);

        await AddToCartAsync(customer, variantId);
        AssertError(await ApplyAsync(customer, code), HttpStatusCode.UnprocessableEntity, "coupon_customer_limit");
        // As if it came from the cart of a guest, whose orders nobody knows.
        await WithDatabaseAsync(async db =>
        {
            var userId = await db.Orders.Where(order => order.Id == first).Select(order => order.UserId).SingleAsync(Cancellation);
            await db.Carts.Where(cart => cart.UserId == userId).ExecuteUpdateAsync(
                set => set.SetProperty(cart => cart.CouponCode, code), Cancellation);
        });

        Assert.Equal((code, "CustomerLimitReached", 0m, false), CouponOf(await GetCartAsync(customer)));
        AssertError(await PlaceAsync(customer, 120), HttpStatusCode.UnprocessableEntity, "coupon_customer_limit");
        await AssertUsedAsync(couponId, first);
    }

    [Fact]
    public async Task Coupon_that_ends_after_it_was_applied_is_refused()
    {
        var variantId = await AddForSaleAsync(stock: 9);
        var (couponId, code) = await AddCouponAsync(new { discountType = "FixedAmount", discountValue = 40 });
        var customer = await NewCustomerAsync();
        await AddToCartAsync(customer, variantId);
        await ApplyAsync(customer, code);
        await WithDatabaseAsync(db => db.Coupons.Where(coupon => coupon.Id == couponId).ExecuteUpdateAsync(
            set => set.SetProperty(coupon => coupon.EndsAt, DateTimeOffset.UtcNow.AddMinutes(-1)), Cancellation));

        var preview = (await PreviewAsync(customer)).Data;
        Assert.Equal((code, "Expired", 0m, false), CouponOf(preview.GetProperty("cart")));
        Assert.Equal(160, preview.GetProperty("price").GetProperty("grandTotal").GetDecimal());
        foreach (var total in new[] { 120, 160 })
        {
            AssertError(
                await PlaceAsync(customer, total), HttpStatusCode.UnprocessableEntity, "coupon_expired");
        }

        await AssertStockAsync(variantId, onHand: 9, reserved: 0);
    }

    [Fact]
    public async Task Category_stands_for_everything_below_it()
    {
        var parentId = await AddCategoryAsync(null);
        var childId = await AddCategoryAsync(parentId);
        var (inside, outside) = (await AddPublishedAsync("S"), await AddPublishedAsync("S"));
        await WithDatabaseAsync(async db =>
        {
            var product = await db.Products.SingleAsync(product => product.Id == inside.Id, Cancellation);
            product.Categories.Add(await db.Categories.SingleAsync(category => category.Id == childId, Cancellation));
            await db.SaveChangesAsync(Cancellation);
        });
        await ReceiveAsync(inside.VariantIds[0], 9);
        await ReceiveAsync(outside.VariantIds[0], 9);
        var (_, code) = await AddCouponAsync(
            new { discountType = "Percentage", discountValue = 25, categoryIds = new[] { parentId } });
        var customer = await NewCustomerAsync();
        await AddToCartAsync(customer, outside.VariantIds[0], 2);
        AssertError(await ApplyAsync(customer, code), HttpStatusCode.UnprocessableEntity, "coupon_no_matching_items");

        await AddToCartAsync(customer, inside.VariantIds[0], 2);
        Assert.Equal((code, null, 50m, false), CouponOf((await ApplyAsync(customer, code)).Data));
        var order = (await PlaceAsync(customer, 410)).Data;

        Assert.Equal(
            [0, 50],
            order.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("discountAmount").GetDecimal()));
    }

    [Fact]
    public async Task Only_free_shipping_changes_the_delivery()
    {
        await ResetStoreAsync(shippingPrice: 60, freeShippingThreshold: 300);
        var variantId = await AddForSaleAsync(stock: 9);
        var customer = await NewCustomerAsync();
        var (couponId, freeShipping) = await AddCouponAsync(new { discountType = "FreeShipping" });
        await AddToCartAsync(customer, variantId);
        Assert.Equal((freeShipping, null, 0m, true), CouponOf((await ApplyAsync(customer, freeShipping)).Data));
        var order = (await PlaceAsync(customer, 100)).Data;
        Assert.Equal((100, 0, 12.28m, 100), Amounts(order));
        await AssertUsedAsync(couponId, Id(order));

        // A discount doesn't take the free delivery away that the products earned.
        var (_, half) = await AddCouponAsync(new { discountType = "Percentage", discountValue = 50 });
        await AddToCartAsync(customer, variantId, 3);
        await ApplyAsync(customer, half);
        Assert.Equal(150, await TotalAsync(customer));
    }

    [Fact]
    public async Task Codes_can_not_be_guessed_quickly()
    {
        var customer = await NewCustomerAsync();
        await using var limited = Factory.WithWebHostBuilder(builder =>
            builder.UseSetting("RateLimiting:CouponsPerMinute", "2"));
        using var client = CreateClient(limited);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", customer.Token);
        List<HttpStatusCode> statuses = [];
        for (var attempt = 0; attempt < 3; attempt++)
        {
            using var response = await client.PutAsJsonAsync($"{Cart}/coupon", new { code = "GUESS" }, Cancellation);
            statuses.Add(response.StatusCode);
        }

        Assert.Equal(
            [HttpStatusCode.UnprocessableEntity, HttpStatusCode.UnprocessableEntity, HttpStatusCode.TooManyRequests],
            statuses);
    }

    // The tests share one database, so every code is new.
    private static string NewCode() => $"C{Guid.NewGuid():N}"[..20].ToUpperInvariant();

    private static (string? Code, string? Problem, decimal Discount, bool FreeShipping) CouponOf(JsonElement cart)
    {
        var coupon = cart.GetProperty("coupon");
        return (
            coupon.GetProperty("code").GetString(),
            coupon.GetProperty("problem").GetString(),
            coupon.GetProperty("discount").GetDecimal(),
            coupon.GetProperty("freeShipping").GetBoolean());
    }

    private async Task<(Guid Id, string Code)> AddCouponAsync(object terms)
    {
        var body = JsonSerializer.SerializeToNode(terms)!.AsObject();
        var code = NewCode();
        body["code"] = code;
        var added = await SendToAsync(HttpMethod.Post, Coupons, Token, body);
        Assert.Equal(HttpStatusCode.Created, added.Status);
        return (Id(added.Data), code);
    }

    private async Task<Guid> AddCategoryAsync(Guid? parentId)
    {
        var added = await SendToAsync(
            HttpMethod.Post, "/api/v1/admin/categories", Token, new { name = NewCode(), parentId });
        Assert.Equal(HttpStatusCode.Created, added.Status);
        return Id(added.Data);
    }

    private Task<AuthResult> ApplyAsync(Customer customer, string code) =>
        SendToAsync(HttpMethod.Put, $"{Cart}/coupon", customer.Token, new { code });

    private async Task<JsonElement> GetCartAsync(Customer customer) => (await GetAsync(Cart, customer.Token)).Data;

    private async Task<decimal> TotalAsync(Customer customer) =>
        (await PreviewAsync(customer)).Data.GetProperty("price").GetProperty("grandTotal").GetDecimal();

    /// <summary>One piece with 40 pounds off.</summary>
    private async Task<Guid> OrderWithAsync(Customer customer, Guid variantId, string code)
    {
        await AddToCartAsync(customer, variantId);
        await ApplyAsync(customer, code);
        var placed = await PlaceAsync(customer, 120);
        Assert.Equal(HttpStatusCode.Created, placed.Status);
        return Id(placed.Data);
    }

    private async Task<List<JsonElement>> GetUsagesAsync(Guid couponId) =>
        [.. (await GetAsync($"{Coupons}/{couponId}/usages", Token)).Data.GetProperty("items").EnumerateArray()];

    /// <summary>The counter and the list have to agree.</summary>
    private async Task AssertUsedAsync(Guid couponId, params Guid[] orderIds)
    {
        var usages = await GetUsagesAsync(couponId);
        Assert.Equal(orderIds.Reverse(), usages.Select(usage => usage.GetProperty("orderId").GetGuid()));
        var coupon = (await GetAsync($"{Coupons}/{couponId}", Token)).Data;
        Assert.Equal(orderIds.Length, coupon.GetProperty("usedCount").GetInt32());
    }
}
