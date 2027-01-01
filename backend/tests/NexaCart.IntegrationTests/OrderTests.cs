using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public sealed class OrderTests(ApiFactory factory) : OrderTestBase(factory)
{
    [Fact]
    public async Task Cart_becomes_an_order_with_its_stock_reserved()
    {
        var product = await AddPublishedAsync("S", "M");
        await ReceiveAsync(product.VariantIds[0], 10);
        await ReceiveAsync(product.VariantIds[1], 10);
        var customer = await NewCustomerAsync();
        await AddToCartAsync(customer, product.VariantIds[0], 2);
        await AddToCartAsync(customer, product.VariantIds[1]);

        var placed = await PlaceAsync(customer, 360);

        Assert.Equal(HttpStatusCode.Created, placed.Status);
        var order = placed.Data;
        Assert.Matches(@"^\d{6}-\d{6}\z", order.GetProperty("number").GetString());
        Assert.Equal("Pending", order.GetProperty("status").GetString());
        Assert.Equal("CashOnDelivery", order.GetProperty("paymentMethod").GetString());
        Assert.Equal((300, 60, 44.21m, 360), Amounts(order));
        Assert.Equal("Pending", Assert.Single(order.GetProperty("history").EnumerateArray()).GetProperty("status").GetString());
        var first = order.GetProperty("items")[0];
        Assert.Equal(product.Name, first.GetProperty("productName").GetString());
        Assert.Equal($"{product.Name}-S", first.GetProperty("sku").GetString());
        Assert.EndsWith(": S", first.GetProperty("variantDescription").GetString(), StringComparison.Ordinal);
        Assert.Equal(200, first.GetProperty("lineTotal").GetDecimal());
        Assert.Equal("Cairo", order.GetProperty("address").GetProperty("governorateName").GetString());

        await AssertStockAsync(product.VariantIds[0], 10, 2);
        await AssertStockAsync(product.VariantIds[1], 10, 1);
        var moves = await TransactionsAsync($"orderId={Id(order)}");
        Assert.Equal(2, moves.Count);
        Assert.All(moves, move => Assert.Equal(
            order.GetProperty("number").GetString(), move.GetProperty("orderNumber").GetString()));
        Assert.Equal(0, await CountInCartAsync(customer));
        Assert.Equal(order.GetRawText(), (await GetAsync($"{Orders}/{Id(order)}", customer.Token)).Data.GetRawText());
    }

    [Fact]
    public async Task Order_stays_the_same_when_everything_around_it_changes()
    {
        var product = await AddPublishedAsync("S");
        await ReceiveAsync(product.VariantIds[0], 5);
        var customer = await NewCustomerAsync();
        await AddToCartAsync(customer, product.VariantIds[0]);
        var order = (await PlaceAsync(customer, 160)).Data;

        await WithDatabaseAsync(async db =>
        {
            await db.Products.Where(stored => stored.Id == product.Id).ExecuteUpdateAsync(
                set => set.SetProperty(stored => stored.Name, "Renamed").SetProperty(stored => stored.IsPublished, false),
                Cancellation);
            await db.ProductVariants.Where(variant => variant.Id == product.VariantIds[0]).ExecuteUpdateAsync(
                set => set.SetProperty(variant => variant.Price, 999), Cancellation);
        });
        await SendToAsync(HttpMethod.Delete, $"{Addresses}/{customer.AddressId}", customer.Token);
        await ResetStoreAsync(shippingPrice: 90);

        var later = (await GetAsync($"{Orders}/{Id(order)}", customer.Token)).Data;
        Assert.Equal(Amounts(order), Amounts(later));
        Assert.Equal(order.GetProperty("address").GetRawText(), later.GetProperty("address").GetRawText());
        var item = later.GetProperty("items")[0];
        Assert.Equal(product.Name, item.GetProperty("productName").GetString());
        Assert.Equal(100, item.GetProperty("unitPrice").GetDecimal());
        // Customers can't open the product any more.
        Assert.Equal(JsonValueKind.Null, item.GetProperty("slug").ValueKind);
    }

    [Fact]
    public async Task Same_key_makes_one_order_even_at_the_same_moment()
    {
        var variantId = await AddForSaleAsync(stock: 10);
        var customer = await NewCustomerAsync();
        await AddToCartAsync(customer, variantId, 2);
        var key = Guid.NewGuid();

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => PlaceAsync(customer, 260, key)));

        Assert.Single(results, result => result.Status == HttpStatusCode.Created);
        Assert.Equal(7, results.Count(result => result.Status == HttpStatusCode.OK));
        Assert.Single(results.Select(result => Id(result.Data)).Distinct());
        await AssertStockAsync(variantId, 10, 2);

        // What was added later stays in the cart when the old request comes again.
        await AddToCartAsync(customer, variantId);
        Assert.Equal(HttpStatusCode.OK, (await PlaceAsync(customer, 260, key)).Status);
        Assert.Equal(1, await CountInCartAsync(customer));
    }

    [Fact]
    public async Task Two_customers_can_use_the_same_key()
    {
        var variantId = await AddForSaleAsync(stock: 10);
        var key = Guid.NewGuid();
        List<Guid> ids = [];
        foreach (var customer in new[] { await NewCustomerAsync(), await NewCustomerAsync() })
        {
            await AddToCartAsync(customer, variantId);
            var placed = await PlaceAsync(customer, 160, key);
            Assert.Equal(HttpStatusCode.Created, placed.Status);
            ids.Add(Id(placed.Data));
        }

        Assert.NotEqual(ids[0], ids[1]);
    }

    [Fact]
    public async Task Last_pieces_are_sold_once()
    {
        var variantId = await AddForSaleAsync(stock: 3);
        var customers = new List<Customer>();
        for (var index = 0; index < 8; index++)
        {
            var customer = await NewCustomerAsync();
            await AddToCartAsync(customer, variantId);
            customers.Add(customer);
        }

        var results = await Task.WhenAll(customers.Select(customer => PlaceAsync(customer, 160)));

        Assert.Equal(3, results.Count(result => result.Status == HttpStatusCode.Created));
        // Who comes too late sees it in the cart, or a moment later when the stock is reserved.
        Assert.All(results.Where(result => result.Status != HttpStatusCode.Created), result =>
        {
            Assert.Equal(HttpStatusCode.Conflict, result.Status);
            Assert.True(result.Body.GetProperty("code").GetString() is "insufficient_stock" or "cart_has_problems");
        });
        await AssertStockAsync(variantId, 3, 3);
        await WithDatabaseAsync(async db => Assert.Equal(
            3, await db.Orders.CountAsync(order => order.Items.Any(item => item.ProductVariantId == variantId), Cancellation)));
        // The others keep their cart.
        var counts = await Task.WhenAll(customers.Select(CountInCartAsync));
        Assert.Equal(5, counts.Sum());
    }

    [Fact]
    public async Task Customers_ordering_the_same_items_do_not_block_each_other()
    {
        var product = await AddPublishedAsync("S", "M", "L");
        foreach (var variantId in product.VariantIds)
        {
            await ReceiveAsync(variantId, 50);
        }

        var customers = new List<Customer>();
        for (var index = 0; index < 6; index++)
        {
            var customer = await NewCustomerAsync();
            foreach (var variantId in index % 2 == 0 ? product.VariantIds : product.VariantIds.Reverse())
            {
                await AddToCartAsync(customer, variantId);
            }

            customers.Add(customer);
        }

        var results = await Task.WhenAll(customers.Select(customer => PlaceAsync(customer, 360)));

        Assert.All(results, result => Assert.Equal(HttpStatusCode.Created, result.Status));
        Assert.Equal(6, results.Select(result => result.Data.GetProperty("number").GetString()).Distinct().Count());
        await AssertStockAsync(product.VariantIds[0], 50, 6);
    }

    [Fact]
    public async Task Customer_never_pays_a_total_they_did_not_see()
    {
        var variantId = await AddForSaleAsync(stock: 5);
        var customer = await NewCustomerAsync();
        await AddToCartAsync(customer, variantId);
        await ResetStoreAsync(shippingPrice: 70);

        AssertError(await PlaceAsync(customer, 160), HttpStatusCode.Conflict, "total_changed");
        AssertError(await PlaceAsync(customer, 1), HttpStatusCode.Conflict, "total_changed");

        await AssertNothingHappenedAsync(customer, variantId, stock: 5);
        Assert.Equal(HttpStatusCode.Created, (await PlaceAsync(customer, 170)).Status);
    }

    [Fact]
    public async Task Items_that_can_not_be_ordered_stop_the_whole_order()
    {
        var hidden = await AddPublishedAsync("S");
        await ReceiveAsync(hidden.VariantIds[0], 5);
        var fine = await AddForSaleAsync(stock: 5);
        var customer = await NewCustomerAsync();
        await AddToCartAsync(customer, fine);
        await AddToCartAsync(customer, hidden.VariantIds[0]);
        await SendToAsync(HttpMethod.Patch, $"{Products}/{hidden.Id}/status", Token, new { isPublished = false });

        var refused = await PlaceAsync(customer, 260);

        AssertError(refused, HttpStatusCode.Conflict, "cart_has_problems");
        Assert.EndsWith($": {hidden.Name}-S", Message(refused), StringComparison.Ordinal);
        await AssertNothingHappenedAsync(customer, fine, stock: 5, inCart: 2);
        var preview = await PreviewAsync(customer);
        Assert.Equal(HttpStatusCode.OK, preview.Status);
        Assert.Equal(JsonValueKind.Null, preview.Data.GetProperty("price").ValueKind);
        Assert.False(preview.Data.GetProperty("cart").GetProperty("canCheckout").GetBoolean());
    }

    [Fact]
    public async Task Preview_shows_what_the_order_will_cost()
    {
        var variantId = await AddForSaleAsync(stock: 10);
        var customer = await NewCustomerAsync();
        await ResetStoreAsync(shippingPrice: 60, freeShippingThreshold: 300);

        await AddToCartAsync(customer, variantId, 2);
        Assert.Equal((200, 60, 31.93m, 260), Amounts((await PreviewAsync(customer)).Data.GetProperty("price")));

        await AddToCartAsync(customer, variantId);
        var price = (await PreviewAsync(customer)).Data.GetProperty("price");
        Assert.Equal((300, 0, 36.84m, 300), Amounts(price));
        await AssertStockAsync(variantId, 10, 0);

        var order = (await PlaceAsync(customer, price.GetProperty("grandTotal").GetDecimal())).Data;
        Assert.Equal(Amounts(price), Amounts(order));
    }

    [Fact]
    public async Task Impossible_orders_are_refused()
    {
        var variantId = await AddForSaleAsync(stock: 5);
        var customer = await NewCustomerAsync();
        var other = await NewCustomerAsync();
        AssertError(await PlaceAsync(customer, 160), HttpStatusCode.UnprocessableEntity, "cart_empty");
        AssertError(await PreviewAsync(customer), HttpStatusCode.UnprocessableEntity, "cart_empty");
        await AddToCartAsync(customer, variantId);

        var foreign = customer with { AddressId = other.AddressId };
        AssertError(await PlaceAsync(foreign, 160), HttpStatusCode.UnprocessableEntity, "address_not_found");
        AssertError(await PreviewAsync(foreign), HttpStatusCode.UnprocessableEntity, "address_not_found");

        var tooFar = customer with { AddressId = await AddAddressAsync(customer.Token, WithoutDelivery) };
        AssertError(await PlaceAsync(tooFar, 160), HttpStatusCode.UnprocessableEntity, "no_delivery");
        AssertError(await PreviewAsync(tooFar), HttpStatusCode.UnprocessableEntity, "no_delivery");

        await AssertNothingHappenedAsync(customer, variantId, stock: 5);
    }

    [Fact]
    public async Task Request_has_to_be_complete()
    {
        var customer = await NewCustomerAsync();
        var body = new { addressId = customer.AddressId, paymentMethod = "CashOnDelivery", expectedTotal = 160 };

        var withoutKey = await SendToAsync(HttpMethod.Post, Orders, customer.Token, body);
        AssertError(withoutKey, HttpStatusCode.BadRequest, "validation_failed");
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(customer.Token, "not-a-guid", body)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(customer.Token, $"{Guid.NewGuid()}", new { addressId = 1 })).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await PlaceAsync(customer, 160, paymentMethod: "Gold")).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await GetAsync($"{Orders}/preview", customer.Token)).Status);
    }

    [Fact]
    public async Task Customers_only_see_their_own_orders()
    {
        var variantId = await AddForSaleAsync(stock: 10);
        var customer = await NewCustomerAsync();
        var other = await NewCustomerAsync();
        List<Guid> ids = [];
        for (var quantity = 1; quantity <= 3; quantity++)
        {
            await AddToCartAsync(customer, variantId, quantity);
            ids.Add(Id((await PlaceAsync(customer, (quantity * 100) + 60)).Data));
        }

        AssertError(await GetAsync($"{Orders}/{ids[0]}", other.Token), HttpStatusCode.NotFound, "order_not_found");
        Assert.Equal(0, (await GetAsync($"{Orders}/my-orders", other.Token)).Data.GetProperty("totalCount").GetInt32());
        foreach (var path in new[] { $"{Orders}/{ids[0]}", $"{Orders}/my-orders", $"{Orders}/preview?addressId=1" })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync(path, accessToken: null)).Status);
        }

        var page = (await GetAsync($"{Orders}/my-orders?pageSize=2", customer.Token)).Data;
        Assert.Equal(3, page.GetProperty("totalCount").GetInt32());
        Assert.Equal([ids[2], ids[1]], page.GetProperty("items").EnumerateArray().Select(Id));
        Assert.Equal(3, page.GetProperty("items")[0].GetProperty("itemCount").GetInt32());
        Assert.Equal(360, page.GetProperty("items")[0].GetProperty("grandTotal").GetDecimal());
    }

    [Fact]
    public async Task Customer_cancels_until_the_store_prepares_the_order()
    {
        var variantId = await AddForSaleAsync(stock: 5);
        var customer = await NewCustomerAsync();
        await AddToCartAsync(customer, variantId, 2);
        var order = (await PlaceAsync(customer, 260)).Data;
        Assert.True(order.GetProperty("canCancel").GetBoolean());
        await AddToCartAsync(customer, variantId);
        var late = Id((await PlaceAsync(customer, 160)).Data);
        await SetStatusAsync(late, Domain.Orders.OrderStatus.Processing);

        AssertError(await CancelAsync(await NewCustomerAsync(), Id(order)), HttpStatusCode.NotFound, "order_not_found");
        Assert.Equal(HttpStatusCode.BadRequest, (await CancelAsync(customer, Id(order), new string('a', 501))).Status);
        AssertError(await CancelAsync(customer, late), HttpStatusCode.Conflict, "order_status_not_allowed");
        await AssertStockAsync(variantId, 5, 3);

        var cancelled = await CancelAsync(customer, Id(order), " Too slow ");
        Assert.Equal(HttpStatusCode.OK, cancelled.Status);
        Assert.Equal("Cancelled", cancelled.Data.GetProperty("status").GetString());
        Assert.False(cancelled.Data.GetProperty("canCancel").GetBoolean());
        await AssertStockAsync(variantId, 5, 1);
        AssertError(await CancelAsync(customer, Id(order)), HttpStatusCode.Conflict, "order_status_not_allowed");
        await AssertStockAsync(variantId, 5, 1);
        var step = (await GetAsync($"/api/v1/admin/orders/{Id(order)}", Token)).Data.GetProperty("steps")[1];
        Assert.Equal("Too slow", step.GetProperty("note").GetString());
    }

    [Fact]
    public async Task Cancelling_at_the_same_moment_releases_the_stock_once()
    {
        var variantId = await AddForSaleAsync(stock: 5);
        var (customer, other) = (await NewCustomerAsync(), await NewCustomerAsync());
        await AddToCartAsync(customer, variantId, 2);
        await AddToCartAsync(other, variantId);
        var id = Id((await PlaceAsync(customer, 260)).Data);
        await PlaceAsync(other, 160);

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => CancelAsync(customer, id)));

        Assert.Single(results, result => result.Status == HttpStatusCode.OK);
        Assert.Equal(7, results.Count(result => result.Status == HttpStatusCode.Conflict));
        await AssertStockAsync(variantId, 5, 1);
    }

    [Fact]
    public async Task Ordering_again_fills_the_cart_with_what_is_left()
    {
        var product = await AddPublishedAsync("S", "M", "L");
        var (plenty, few, gone) = (product.VariantIds[0], product.VariantIds[1], product.VariantIds[2]);
        await ReceiveAsync(plenty, 20);
        await ReceiveAsync(few, 5);
        await ReceiveAsync(gone, 1);
        var customer = await NewCustomerAsync();
        await AddToCartAsync(customer, plenty, 2);
        await AddToCartAsync(customer, few, 3);
        await AddToCartAsync(customer, gone);
        var id = Id((await PlaceAsync(customer, 660)).Data);
        await AddToCartAsync(customer, plenty);

        var result = await ReorderAsync(customer, id);

        Assert.Equal(HttpStatusCode.OK, result.Status);
        var items = result.Data.GetProperty("cart").GetProperty("items").EnumerateArray()
            .Select(item => (VariantId(item), item.GetProperty("quantity").GetInt32()));
        Assert.Equal([(plenty, 3), (few, 2)], items);
        var changes = result.Data.GetProperty("changes").EnumerateArray()
            .Select(change => (VariantId(change), change.GetProperty("reason").GetString()));
        Assert.Equal([(few, "NotEnoughStock"), (gone, "OutOfStock")], changes);
        // Only ordering reserves.
        await AssertStockAsync(plenty, 20, 2);

        AssertError(await ReorderAsync(await NewCustomerAsync(), id), HttpStatusCode.NotFound, "order_not_found");
        foreach (var action in new[] { "cancel", "reorder" })
        {
            var anonymous = await SendToAsync(HttpMethod.Post, $"{Orders}/{id}/{action}", accessToken: null, new { });
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.Status);
        }
    }

    [Fact]
    public async Task Best_sellers_come_first_without_cancelled_orders()
    {
        var brand = await SendToAsync(
            HttpMethod.Post, "/api/v1/admin/brands", Token, new { name = $"Brand {Guid.NewGuid():N}" });
        var brandId = Id(brand.Data);
        List<Guid> products = [];
        foreach (var quantity in new[] { 2, 5, 9, 0 })
        {
            var product = await AddPublishedAsync("S");
            products.Add(product.Id);
            await WithDatabaseAsync(db => db.Products.Where(stored => stored.Id == product.Id).ExecuteUpdateAsync(
                set => set.SetProperty(stored => stored.BrandId, brandId), Cancellation));
            await ReceiveAsync(product.VariantIds[0], 10);
            if (quantity == 0)
            {
                continue;
            }

            var customer = await NewCustomerAsync();
            await AddToCartAsync(customer, product.VariantIds[0], quantity);
            var id = Id((await PlaceAsync(customer, (quantity * 100) + 60)).Data);
            if (quantity == 9)
            {
                await CancelAsync(customer, id);
            }
        }

        var list = await GetAsync($"/api/v1/products?brandIds={brandId}&sort=BestSelling", accessToken: null);

        // Those that nobody bought come last, the newest first.
        Assert.Equal(
            [products[1], products[0], products[3], products[2]],
            list.Data.GetProperty("items").EnumerateArray().Select(Id));
    }

    private Task<AuthResult> CancelAsync(Customer customer, Guid id, string? reason = null) =>
        SendToAsync(HttpMethod.Post, $"{Orders}/{id}/cancel", customer.Token, new { reason });

    private Task<AuthResult> ReorderAsync(Customer customer, Guid id) =>
        SendToAsync(HttpMethod.Post, $"{Orders}/{id}/reorder", customer.Token);

    private Task SetStatusAsync(Guid id, Domain.Orders.OrderStatus status) =>
        WithDatabaseAsync(db => db.Orders.Where(order => order.Id == id).ExecuteUpdateAsync(
            set => set.SetProperty(order => order.Status, status), Cancellation));

    private async Task AssertNothingHappenedAsync(Customer customer, Guid variantId, int stock, int inCart = 1)
    {
        await AssertStockAsync(variantId, stock, 0);
        Assert.Equal(inCart, await CountInCartAsync(customer));
        Assert.Equal(0, (await GetAsync($"{Orders}/my-orders", customer.Token)).Data.GetProperty("totalCount").GetInt32());
    }
}
