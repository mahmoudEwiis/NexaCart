using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Carts;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public sealed class CartTests(ApiFactory factory) : InventoryTestBase(factory)
{
    private const string Cart = "/api/v1/cart";

    /// <summary>Whoever sends the request: a customer with an access token, or a guest with a cookie.</summary>
    private sealed record Visitor(string? AccessToken = null, string? Cookie = null);

    [Fact]
    public async Task Empty_cart_is_returned_without_making_one()
    {
        var guest = await SendAsync(new Visitor(), HttpMethod.Get);

        Assert.Equal(HttpStatusCode.OK, guest.Status);
        Assert.Empty(guest.SetCookie);
        Assert.Empty(Items(guest.Data));
        Assert.Equal(0, guest.Data.GetProperty("subtotal").GetDecimal());
        Assert.False(guest.Data.GetProperty("canCheckout").GetBoolean());
    }

    [Fact]
    public async Task Customer_adds_changes_and_removes_items()
    {
        var product = await AddPublishedAsync("S", "M");
        await ReceiveAsync(product.VariantIds[0], 20);
        await ReceiveAsync(product.VariantIds[1], 3);
        var customer = await NewCustomerAsync();

        await AddAsync(customer, product.VariantIds[0], 2);
        await AddAsync(customer, product.VariantIds[1]);
        var cart = await AddAsync(customer, product.VariantIds[0], 3);

        Assert.Empty(cart.SetCookie);
        Assert.Equal([(product.VariantIds[0], 5), (product.VariantIds[1], 1)], Quantities(cart.Data));
        Assert.Equal(6, cart.Data.GetProperty("itemCount").GetInt32());
        Assert.Equal(600, cart.Data.GetProperty("subtotal").GetDecimal());
        Assert.True(cart.Data.GetProperty("canCheckout").GetBoolean());
        var (first, second) = (Items(cart.Data)[0], Items(cart.Data)[1]);
        Assert.Equal(product.Name, first.GetProperty("product").GetProperty("name").GetString());
        Assert.Equal("S", first.GetProperty("attributes")[0].GetProperty("value").GetString());
        Assert.Equal(500, first.GetProperty("lineTotal").GetDecimal());
        // Doesn't tell how many there are above the limit.
        Assert.Equal(CartRules.MaxQuantity, first.GetProperty("maxQuantity").GetInt32());
        Assert.Equal(3, second.GetProperty("maxQuantity").GetInt32());

        var changed = await SetQuantityAsync(customer, first, 1);
        Assert.Equal(200, changed.Data.GetProperty("subtotal").GetDecimal());

        var removed = await SendAsync(customer, HttpMethod.Delete, ItemPath(first));
        Assert.Equal([(product.VariantIds[1], 1)], Quantities(removed.Data));

        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(customer, HttpMethod.Delete)).Status);
        Assert.Empty(await GetQuantitiesAsync(customer));
        // Adding to a cart reserves nothing.
        await AssertStockAsync(product.VariantIds[0], 20, 0);
    }

    [Fact]
    public async Task Guest_cart_belongs_to_a_cookie()
    {
        var variantId = await AddForSaleAsync(stock: 5);

        var added = await AddAsync(new Visitor(), variantId, 2);
        var guest = GuestOf(added);

        foreach (var attribute in new[] { "httponly", "secure", "samesite=strict", "path=/api/v1/cart", "expires=" })
        {
            Assert.Contains(attribute, added.SetCookie, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Equal([(variantId, 2)], await GetQuantitiesAsync(guest));
        Assert.Empty(await GetQuantitiesAsync(new Visitor()));
        // The same cart keeps the same secret, and the database only knows its hash.
        Assert.Equal(guest, GuestOf(await AddAsync(guest, variantId)));
        await WithDatabaseAsync(async db =>
            Assert.False(await db.Carts.AnyAsync(cart => cart.GuestTokenHash == guest.Cookie, Cancellation)));

        var cleared = await SendAsync(guest, HttpMethod.Delete);
        Assert.StartsWith("guest_cart=;", cleared.SetCookie, StringComparison.Ordinal);
        Assert.Empty(await GetQuantitiesAsync(guest));
    }

    [Fact]
    public async Task Guest_can_not_choose_the_secret()
    {
        var variantId = await AddForSaleAsync(stock: 5);

        var guest = GuestOf(await AddAsync(new Visitor(Cookie: "chosen"), variantId));

        Assert.NotEqual("chosen", guest.Cookie);
        Assert.Empty(await GetQuantitiesAsync(new Visitor(Cookie: "chosen")));
    }

    [Fact]
    public async Task Expired_guest_cart_is_gone()
    {
        var variantId = await AddForSaleAsync(stock: 5);
        var guest = GuestOf(await AddAsync(new Visitor(), variantId));
        var itemId = Guid.Empty;
        await WithDatabaseAsync(async db =>
        {
            itemId = await db.Carts.Where(cart => cart.Items.Any(item => item.ProductVariantId == variantId))
                .Select(cart => cart.Items[0].Id).SingleAsync(Cancellation);
            await db.Carts
                .Where(cart => cart.Items.Any(item => item.Id == itemId))
                .ExecuteUpdateAsync(
                    set => set.SetProperty(cart => cart.ExpiresAt, DateTimeOffset.UtcNow.AddSeconds(-1)), Cancellation);
        });

        Assert.Empty(await GetQuantitiesAsync(guest));

        // The next new guest takes the rubbish out.
        var next = GuestOf(await AddAsync(guest, variantId));
        Assert.NotEqual(guest, next);
        await WithDatabaseAsync(async db =>
            Assert.False(await db.Carts.AnyAsync(cart => cart.Items.Any(item => item.Id == itemId), Cancellation)));
    }

    [Fact]
    public async Task Ended_session_does_not_turn_the_customer_into_a_guest()
    {
        var variantId = await AddForSaleAsync(stock: 5);
        var visitor = new Visitor("expired", GuestOf(await AddAsync(new Visitor(), variantId)).Cookie);

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(visitor, HttpMethod.Get)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await TryAddAsync(visitor, variantId)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await MergeAsync(new Visitor(Cookie: visitor.Cookie))).Status);
    }

    [Fact]
    public async Task Items_of_others_look_like_missing_ones()
    {
        var variantId = await AddForSaleAsync(stock: 5);
        var owner = await NewCustomerAsync();
        var item = Items((await AddAsync(owner, variantId)).Data)[0];
        var other = await NewCustomerAsync();
        await AddAsync(other, variantId);

        foreach (var visitor in new[] { other, new Visitor(), GuestOf(await AddAsync(new Visitor(), variantId)) })
        {
            AssertError(await SetQuantityAsync(visitor, item, 2), HttpStatusCode.NotFound, "cart_item_not_found");
            AssertError(
                await SendAsync(visitor, HttpMethod.Delete, ItemPath(item)),
                HttpStatusCode.NotFound,
                "cart_item_not_found");
        }

        Assert.Equal([(variantId, 1)], await GetQuantitiesAsync(owner));
    }

    [Fact]
    public async Task Cart_takes_no_more_than_can_be_ordered()
    {
        var few = await AddForSaleAsync(stock: 3);
        var many = await AddForSaleAsync(stock: 50);
        await ReserveAsync(NewOrderId(), (few, 1));
        var customer = await NewCustomerAsync();
        var item = Items((await AddAsync(customer, few, 2)).Data)[0];

        AssertError(await TryAddAsync(customer, few), HttpStatusCode.Conflict, "insufficient_stock");
        AssertError(await SetQuantityAsync(customer, item, 3), HttpStatusCode.Conflict, "insufficient_stock");
        await AddAsync(customer, many, CartRules.MaxQuantity);
        AssertError(await TryAddAsync(customer, many), HttpStatusCode.UnprocessableEntity, "cart_quantity_limit");
        foreach (var quantity in new[] { 0, -1, CartRules.MaxQuantity + 1 })
        {
            AssertError(
                await TryAddAsync(customer, many, quantity), HttpStatusCode.BadRequest, "validation_failed");
            AssertError(
                await SetQuantityAsync(customer, item, quantity), HttpStatusCode.BadRequest, "validation_failed");
        }

        Assert.Equal([(few, 2), (many, CartRules.MaxQuantity)], await GetQuantitiesAsync(customer));
    }

    [Fact]
    public async Task Only_what_is_for_sale_can_be_added()
    {
        var unpublished = (await AddProductAsync("S")).VariantIds[0];
        await ReceiveAsync(unpublished, 5);

        AssertError(
            await TryAddAsync(new Visitor(), unpublished), HttpStatusCode.UnprocessableEntity, "variant_unavailable");
        AssertError(
            await TryAddAsync(new Visitor(), Guid.NewGuid()), HttpStatusCode.UnprocessableEntity, "variant_unavailable");
    }

    [Fact]
    public async Task Cart_shows_what_changed_since_the_items_were_added()
    {
        var hidden = await AddPublishedAsync("S");
        await ReceiveAsync(hidden.VariantIds[0], 5);
        var soldOut = await AddForSaleAsync(stock: 2);
        var fewer = await AddForSaleAsync(stock: 5);
        var customer = await NewCustomerAsync();
        await AddAsync(customer, hidden.VariantIds[0]);
        await AddAsync(customer, soldOut);
        await AddAsync(customer, fewer, 5);

        await SendToAsync(HttpMethod.Patch, $"{Products}/{hidden.Id}/status", Token, new { isPublished = false });
        await ReserveAsync(NewOrderId(), (soldOut, 2), (fewer, 2));
        var cart = (await SendAsync(customer, HttpMethod.Get)).Data;

        Assert.Equal(
            [("Unavailable", 0), ("OutOfStock", 0), ("NotEnoughStock", 3)],
            Items(cart).Select(item =>
                (item.GetProperty("problem").GetString(), item.GetProperty("maxQuantity").GetInt32())));
        Assert.Equal(500, cart.GetProperty("subtotal").GetDecimal());
        Assert.False(cart.GetProperty("canCheckout").GetBoolean());
        AssertError(
            await SetQuantityAsync(customer, Items(cart)[0], 1),
            HttpStatusCode.UnprocessableEntity,
            "variant_unavailable");

        await SetQuantityAsync(customer, Items(cart)[2], 3);
        await SendAsync(customer, HttpMethod.Delete, ItemPath(Items(cart)[0]));
        var repaired = (await SendAsync(customer, HttpMethod.Delete, ItemPath(Items(cart)[1]))).Data;
        Assert.True(repaired.GetProperty("canCheckout").GetBoolean());
    }

    [Fact]
    public async Task Cart_does_not_keep_a_variant_from_being_deleted()
    {
        var product = await AddPublishedAsync("S");
        var customer = await NewCustomerAsync();
        // Without stock there is no history, but then it can't be added either.
        await WithDatabaseAsync(async db =>
        {
            var userId = (await GetMeAsync(customer.AccessToken)).Data.GetProperty("id").GetGuid();
            var cart = new Domain.Carts.Cart { UserId = userId };
            cart.Items.Add(new Domain.Carts.CartItem { ProductVariantId = product.VariantIds[0], Quantity = 1 });
            db.Carts.Add(cart);
            await db.SaveChangesAsync(Cancellation);
        });

        var deleted = await SendToAsync(HttpMethod.Delete, $"{Products}/{product.Id}", Token);

        Assert.Equal(HttpStatusCode.NoContent, deleted.Status);
        Assert.Empty(await GetQuantitiesAsync(customer));
    }

    [Fact]
    public async Task Clicks_at_the_same_moment_make_one_cart_within_the_stock()
    {
        var variantId = await AddForSaleAsync(stock: 5);
        var customer = await NewCustomerAsync();

        var results = await Task.WhenAll(Enumerable.Range(0, 9).Select(_ => TryAddAsync(customer, variantId)));

        Assert.Equal(5, results.Count(result => result.Status == HttpStatusCode.OK));
        Assert.All(
            results.Where(result => result.Status != HttpStatusCode.OK),
            result => AssertError(result, HttpStatusCode.Conflict, "insufficient_stock"));
        Assert.Equal([(variantId, 5)], await GetQuantitiesAsync(customer));
    }

    [Fact]
    public async Task Full_cart_takes_more_of_the_same_but_nothing_new()
    {
        var customer = await NewCustomerAsync();
        var guest = new Visitor();
        var product = await AddPublishedAsync(
            [.. Enumerable.Range(0, CartRules.MaxItems + 1).Select(size => $"{size}")]);
        await WithDatabaseAsync(db => db.Inventories
            .Where(stock => product.VariantIds.Contains(stock.ProductVariantId))
            .ExecuteUpdateAsync(set => set.SetProperty(stock => stock.OnHandQuantity, 5), Cancellation));
        foreach (var variantId in product.VariantIds.SkipLast(1))
        {
            await AddAsync(customer, variantId);
        }

        var last = product.VariantIds[^1];
        AssertError(await TryAddAsync(customer, last), HttpStatusCode.UnprocessableEntity, "cart_full");
        await AddAsync(customer, product.VariantIds[0]);

        guest = GuestOf(await AddAsync(guest, last));
        AssertChange(await MergeAsync(customer with { Cookie = guest.Cookie }), last, 1, 0, "CartFull");
    }

    [Fact]
    public async Task Merge_adds_the_carts_up_and_happens_once()
    {
        var both = await AddForSaleAsync(stock: 9);
        var onlyGuest = await AddForSaleAsync(stock: 9);
        var customer = await NewCustomerAsync();
        await AddAsync(customer, both, 2);
        var guest = GuestOf(await AddAsync(new Visitor(), both, 3));
        await AddAsync(guest, onlyGuest);

        // A customer's request ignores the guest's cart until they are merged.
        customer = customer with { Cookie = guest.Cookie };
        Assert.Equal([(both, 2)], await GetQuantitiesAsync(customer));

        var merges = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => MergeAsync(customer)));

        Assert.All(merges, merge =>
        {
            Assert.Equal(HttpStatusCode.OK, merge.Status);
            Assert.Equal([(both, 5), (onlyGuest, 1)], Quantities(merge.Data.GetProperty("cart")));
            Assert.Empty(merge.Data.GetProperty("changes").EnumerateArray());
            Assert.StartsWith("guest_cart=;", merge.SetCookie, StringComparison.Ordinal);
        });
        Assert.Empty(await GetQuantitiesAsync(guest));
    }

    [Fact]
    public async Task Coupon_of_a_guest_moves_to_a_customer_without_one()
    {
        var variantId = await AddForSaleAsync(stock: 9);
        var (guestCode, ownCode) = (await AddCouponAsync(), await AddCouponAsync());
        var guest = GuestOf(await AddAsync(new Visitor(), variantId));
        var applied = await ApplyAsync(guest, guestCode);
        Assert.Equal(guest, GuestOf(applied));
        Assert.Equal(guestCode, CouponCodeOf(applied.Data));

        var customer = await NewCustomerAsync();
        var merged = await MergeAsync(customer with { Cookie = guest.Cookie });
        Assert.Equal(guestCode, CouponCodeOf(merged.Data.GetProperty("cart")));

        var other = await NewCustomerAsync();
        await AddAsync(other, variantId);
        await ApplyAsync(other, ownCode);
        guest = GuestOf(await AddAsync(new Visitor(), variantId));
        await ApplyAsync(guest, guestCode);
        merged = await MergeAsync(other with { Cookie = guest.Cookie });
        Assert.Equal(ownCode, CouponCodeOf(merged.Data.GetProperty("cart")));
    }

    [Fact]
    public async Task First_cart_of_a_customer_can_come_from_a_merge()
    {
        var variantId = await AddForSaleAsync(stock: 5);
        var customer = await NewCustomerAsync();
        Assert.Empty(Items((await MergeAsync(customer)).Data.GetProperty("cart")));

        var guest = GuestOf(await AddAsync(new Visitor(), variantId, 2));
        await MergeAsync(customer with { Cookie = guest.Cookie });

        Assert.Equal([(variantId, 2)], await GetQuantitiesAsync(customer));
    }

    [Fact]
    public async Task Merge_never_exceeds_what_can_be_ordered_and_says_what_changed()
    {
        var few = await AddForSaleAsync(stock: 4);
        var many = await AddForSaleAsync(stock: 50);
        var soldOut = await AddForSaleAsync(stock: 2);
        var hidden = await AddPublishedAsync("S");
        await ReceiveAsync(hidden.VariantIds[0], 5);

        var customer = await NewCustomerAsync();
        await AddAsync(customer, few, 3);
        await AddAsync(customer, many, 6);
        var guest = GuestOf(await AddAsync(new Visitor(), few, 2));
        await AddAsync(guest, many, 7);
        await AddAsync(guest, soldOut, 2);
        await AddAsync(guest, hidden.VariantIds[0]);
        await ReserveAsync(NewOrderId(), (soldOut, 2));
        await SendToAsync(HttpMethod.Patch, $"{Products}/{hidden.Id}/status", Token, new { isPublished = false });

        var merged = await MergeAsync(customer with { Cookie = guest.Cookie });

        Assert.Equal([(few, 4), (many, CartRules.MaxQuantity)], Quantities(merged.Data.GetProperty("cart")));
        Assert.True(merged.Data.GetProperty("cart").GetProperty("canCheckout").GetBoolean());
        Assert.Equal(4, merged.Data.GetProperty("changes").GetArrayLength());
        AssertChange(merged, few, 5, 4, "NotEnoughStock");
        AssertChange(merged, many, 13, 10, "QuantityLimit");
        AssertChange(merged, soldOut, 2, 0, "OutOfStock");
        AssertChange(merged, hidden.VariantIds[0], 1, 0, "Unavailable");
    }

    [Fact]
    public async Task Merge_keeps_what_the_customer_had_when_it_is_sold_out()
    {
        var variantId = await AddForSaleAsync(stock: 3);
        var customer = await NewCustomerAsync();
        await AddAsync(customer, variantId, 2);
        var guest = GuestOf(await AddAsync(new Visitor(), variantId));
        await ReserveAsync(NewOrderId(), (variantId, 3));

        var merged = await MergeAsync(customer with { Cookie = guest.Cookie });

        AssertChange(merged, variantId, 3, 2, "OutOfStock");
        Assert.Equal([(variantId, 2)], Quantities(merged.Data.GetProperty("cart")));
    }

    private async Task<Guid> AddForSaleAsync(int stock)
    {
        var variantId = (await AddPublishedAsync("S")).VariantIds[0];
        await ReceiveAsync(variantId, stock);
        return variantId;
    }

    private async Task<string> AddCouponAsync()
    {
        var code = $"C{Guid.NewGuid():N}"[..20].ToUpperInvariant();
        var added = await SendToAsync(
            HttpMethod.Post,
            "/api/v1/admin/coupons",
            Token,
            new { code, discountType = "FixedAmount", discountValue = 10 });
        Assert.Equal(HttpStatusCode.Created, added.Status);
        return code;
    }

    private Task<AuthResult> ApplyAsync(Visitor visitor, string code) =>
        SendAsync(visitor, HttpMethod.Put, "/coupon", new { code });

    private static string? CouponCodeOf(JsonElement cart) =>
        cart.GetProperty("coupon").GetProperty("code").GetString();

    private async Task<Visitor> NewCustomerAsync() => new((await SignInNewUserAsync()).AccessToken);

    private static Visitor GuestOf(AuthResult result)
    {
        Assert.StartsWith("guest_cart=", result.SetCookie, StringComparison.Ordinal);
        return new Visitor(Cookie: result.SetCookie.Split(';')[0].Split('=', 2)[1]);
    }

    private Task<AuthResult> SendAsync(Visitor visitor, HttpMethod method, string path = "", object? body = null)
    {
        var request = new HttpRequestMessage(method, Cart + path)
        {
            Content = body is null ? null : JsonContent.Create(body)
        };
        if (visitor.AccessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", visitor.AccessToken);
        }

        if (visitor.Cookie is not null)
        {
            request.Headers.Add("Cookie", $"guest_cart={visitor.Cookie}");
        }

        return SendAsync(request, Factory);
    }

    private Task<AuthResult> TryAddAsync(Visitor visitor, Guid variantId, int quantity = 1) =>
        SendAsync(visitor, HttpMethod.Post, "/items", new { variantId, quantity });

    private async Task<AuthResult> AddAsync(Visitor visitor, Guid variantId, int quantity = 1)
    {
        var added = await TryAddAsync(visitor, variantId, quantity);
        Assert.Equal(HttpStatusCode.OK, added.Status);
        return added;
    }

    private Task<AuthResult> SetQuantityAsync(Visitor visitor, JsonElement item, int quantity) =>
        SendAsync(visitor, HttpMethod.Put, ItemPath(item), new { quantity });

    private Task<AuthResult> MergeAsync(Visitor visitor) => SendAsync(visitor, HttpMethod.Post, "/merge");

    private static string ItemPath(JsonElement item) => $"/items/{item.GetProperty("id").GetGuid()}";

    private static List<JsonElement> Items(JsonElement cart) => [.. cart.GetProperty("items").EnumerateArray()];

    private static List<(Guid VariantId, int Quantity)> Quantities(JsonElement cart) =>
        [.. Items(cart).Select(item => (VariantId(item), item.GetProperty("quantity").GetInt32()))];

    private async Task<List<(Guid VariantId, int Quantity)>> GetQuantitiesAsync(Visitor visitor)
    {
        var cart = await SendAsync(visitor, HttpMethod.Get);
        Assert.Equal(HttpStatusCode.OK, cart.Status);
        return Quantities(cart.Data);
    }

    private static void AssertChange(AuthResult merged, Guid variantId, int requested, int quantity, string reason)
    {
        Assert.Equal(HttpStatusCode.OK, merged.Status);
        var change = Assert.Single(
            merged.Data.GetProperty("changes").EnumerateArray(), change => VariantId(change) == variantId);
        Assert.Equal(
            (requested, quantity, reason),
            (change.GetProperty("requested").GetInt32(),
                change.GetProperty("quantity").GetInt32(),
                change.GetProperty("reason").GetString()));
    }
}
