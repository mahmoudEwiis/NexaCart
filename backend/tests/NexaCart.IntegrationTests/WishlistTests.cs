using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Wishlists;
using NexaCart.Domain.Catalog;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public sealed class WishlistTests(ApiFactory factory) : InventoryTestBase(factory)
{
    private const string Wishlist = "/api/v1/wishlist";

    [Fact]
    public async Task Products_are_saved_once_and_listed_with_the_last_one_first()
    {
        var customer = await NewCustomerAsync();
        var first = await AddPublishedAsync("S");
        var second = await AddPublishedAsync("S", "M");
        await ReceiveAsync(first.VariantIds[0], 1);

        await SaveAsync(customer, first.Id);
        await SaveAsync(customer, second.Id);
        await SaveAsync(customer, first.Id);

        var items = await ListAsync(customer, "");
        Assert.Equal([second.Id, first.Id], items.Select(Id));
        Assert.Equal(new HashSet<Guid> { first.Id, second.Id }, (await IdsAsync(customer)).ToHashSet());
        Assert.True(items[1].GetProperty("inStock").GetBoolean());
        // Can go straight to the cart. The other one needs a choice.
        Assert.Equal(first.VariantIds[0], items[1].GetProperty("variantId").GetGuid());
        Assert.Equal(JsonValueKind.Null, items[0].GetProperty("variantId").ValueKind);
        Assert.Equal([first.Id], (await ListAsync(customer, "?page=2&pageSize=1")).Select(Id));
    }

    [Fact]
    public async Task Removing_a_product_can_be_repeated_and_leaves_other_users_alone()
    {
        var (customer, other) = (await NewCustomerAsync(), await NewCustomerAsync());
        var product = await AddPublishedAsync("S");
        await SaveAsync(customer, product.Id);
        await SaveAsync(other, product.Id);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var removed = await SendToAsync(HttpMethod.Delete, $"{Wishlist}/{product.Id}", customer);
            Assert.Equal(HttpStatusCode.NoContent, removed.Status);
        }

        Assert.Empty(await IdsAsync(customer));
        Assert.Equal([product.Id], await IdsAsync(other));
    }

    [Fact]
    public async Task Hidden_products_can_not_be_saved_and_return_when_they_are_published_again()
    {
        var customer = await NewCustomerAsync();
        var product = await AddPublishedAsync("S");
        await SaveAsync(customer, product.Id);

        await PublishAsync(product, false);
        Assert.Empty(await ListAsync(customer, ""));
        Assert.Empty(await IdsAsync(customer));
        AssertError(
            await TrySaveAsync(await NewCustomerAsync(), product.Id), HttpStatusCode.NotFound, "product_not_found");
        AssertError(await TrySaveAsync(customer, Guid.NewGuid()), HttpStatusCode.NotFound, "product_not_found");

        await PublishAsync(product, true);
        Assert.Single(await ListAsync(customer, ""));
    }

    [Fact]
    public async Task Saved_product_can_still_be_deleted()
    {
        var customer = await NewCustomerAsync();
        var product = await AddPublishedAsync("S");
        await SaveAsync(customer, product.Id);

        var deleted = await SendToAsync(HttpMethod.Delete, $"{Products}/{product.Id}", Token);

        Assert.Equal(HttpStatusCode.NoContent, deleted.Status);
        Assert.Empty(await IdsAsync(customer));
    }

    [Fact]
    public async Task Requests_at_the_same_moment_keep_the_limit()
    {
        var login = await SignInNewUserAsync();
        var customer = login.AccessToken;
        var products = new List<AddedProduct>();
        for (var index = 0; index < 4; index++)
        {
            products.Add(await AddPublishedAsync("S"));
        }

        // Room for two more.
        await WithDatabaseAsync(async db =>
        {
            var fillers = Enumerable.Range(0, WishlistRules.MaxItems - 2)
                .Select(_ => new Product { Name = "Filler", Slug = $"filler-{Guid.NewGuid():N}" })
                .ToList();
            db.Products.AddRange(fillers);
            await db.SaveChangesAsync(Cancellation);
            db.WishlistItems.AddRange(fillers.Select(filler => new Domain.Wishlists.WishlistItem
            {
                UserId = UserId(login),
                ProductId = filler.Id,
                CreatedAt = DateTimeOffset.UtcNow
            }));
            await db.SaveChangesAsync(Cancellation);
        });

        var results = await Task.WhenAll(
            products.Concat(products).Select(product => TrySaveAsync(customer, product.Id)));

        Assert.Equal(2, (await IdsAsync(customer)).Count);
        Assert.All(
            results.Where(result => result.Status != HttpStatusCode.NoContent),
            result => AssertError(result, HttpStatusCode.UnprocessableEntity, "wishlist_full"));
        await WithDatabaseAsync(async db =>
        {
            await db.Products.Where(product => product.Name == "Filler").ExecuteDeleteAsync(Cancellation);
        });
    }

    [Fact]
    public async Task Wishlist_needs_a_signed_in_user() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync(Wishlist, accessToken: null)).Status);

    private async Task<string> NewCustomerAsync() => (await SignInNewUserAsync()).AccessToken;

    private Task<AuthResult> TrySaveAsync(string customer, Guid productId) =>
        SendToAsync(HttpMethod.Put, $"{Wishlist}/{productId}", customer);

    private async Task SaveAsync(string customer, Guid productId) =>
        Assert.Equal(HttpStatusCode.NoContent, (await TrySaveAsync(customer, productId)).Status);

    private async Task PublishAsync(AddedProduct product, bool isPublished) => Assert.Equal(
        HttpStatusCode.OK,
        (await SendToAsync(HttpMethod.Patch, $"{Products}/{product.Id}/status", Token, new { isPublished })).Status);

    private async Task<List<JsonElement>> ListAsync(string customer, string query)
    {
        var result = await GetAsync(Wishlist + query, customer);
        Assert.Equal(HttpStatusCode.OK, result.Status);
        return [.. result.Data.GetProperty("items").EnumerateArray()];
    }

    private async Task<List<Guid>> IdsAsync(string customer) =>
        [.. (await GetAsync($"{Wishlist}/ids", customer)).Data.EnumerateArray().Select(id => id.GetGuid())];

    private static Guid Id(JsonElement product) => product.GetProperty("id").GetGuid();
}
