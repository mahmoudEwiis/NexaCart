using System.Net;
using System.Text.Json;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

/// <summary>What customers are told about the stock.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class StoreAvailabilityTests(ApiFactory factory) : InventoryTestBase(factory)
{
    [Fact]
    public async Task Page_says_which_variants_can_be_bought()
    {
        var product = await AddPublishedAsync("S", "M", "L");
        var (none, few, many) = (product.VariantIds[0], product.VariantIds[1], product.VariantIds[2]);
        await ReceiveAsync(few, 7);
        await ReceiveAsync(many, 6);
        await ReserveAsync(NewOrderId(), (few, 4));

        var variants = (await GetAsync($"/api/v1/products/{product.Id}", accessToken: null)).Data.GetProperty("variants")
            .EnumerateArray().ToDictionary(variant => variant.GetProperty("id").GetInt32());

        AssertStock(variants[none], "OutOfStock", left: null);
        AssertStock(variants[few], "LowStock", left: 3);
        // How many there really are stays a secret.
        AssertStock(variants[many], "InStock", left: null);
    }

    [Fact]
    public async Task List_shows_and_filters_what_is_in_stock()
    {
        var product = await AddPublishedAsync("S", "M");
        Assert.False(await IsInStockAsync(product));
        Assert.Empty(await SearchAsync(product, "&inStock=true"));

        await ReceiveAsync(product.VariantIds[1], 2);
        Assert.True(await IsInStockAsync(product));
        Assert.Single(await SearchAsync(product, "&inStock=true&maxPrice=100"));
        Assert.Empty(await SearchAsync(product, "&inStock=true&onSale=true"));

        // The last pieces are kept for somebody else.
        await ReserveAsync(NewOrderId(), (product.VariantIds[1], 2));
        Assert.False(await IsInStockAsync(product));
        Assert.Empty(await SearchAsync(product, "&inStock=true"));
    }

    [Fact]
    public async Task Filters_have_to_match_the_same_variant()
    {
        var product = await AddPublishedAsync("S", "M");
        await ReceiveAsync(product.VariantIds[1], 1);
        await SendToAsync(HttpMethod.Put, $"{Products}/{product.Id}", Token, new
        {
            name = product.Name,
            isPublished = true,
            version = (await GetAsync($"{Products}/{product.Id}", Token)).Data.GetProperty("version").GetString(),
            variants = new[]
            {
                Variant(product.VariantIds[0], $"{product.Name}-S", "S", price: 50),
                Variant(product.VariantIds[1], $"{product.Name}-M", "M", price: 90)
            }
        });

        // The cheap one is sold out.
        Assert.Single(await SearchAsync(product, "&maxPrice=60"));
        Assert.Empty(await SearchAsync(product, "&maxPrice=60&inStock=true"));
        Assert.Single(await SearchAsync(product, "&maxPrice=95&inStock=true"));
    }

    private async Task<AddedProduct> AddPublishedAsync(params string[] sizes)
    {
        var product = await AddProductAsync(sizes);
        var published = await SendToAsync(
            HttpMethod.Patch, $"{Products}/{product.Id}/status", Token, new { isPublished = true });
        Assert.Equal(HttpStatusCode.OK, published.Status);
        return product;
    }

    private async Task<List<JsonElement>> SearchAsync(AddedProduct product, string filters = "")
    {
        var result = await GetAsync($"/api/v1/products?search={product.Name}{filters}", accessToken: null);
        Assert.Equal(HttpStatusCode.OK, result.Status);
        return [.. result.Data.GetProperty("items").EnumerateArray()];
    }

    private async Task<bool> IsInStockAsync(AddedProduct product) =>
        Assert.Single(await SearchAsync(product)).GetProperty("inStock").GetBoolean();

    private static void AssertStock(JsonElement variant, string status, int? left)
    {
        Assert.Equal(status, variant.GetProperty("stock").GetString());
        var quantity = variant.GetProperty("quantityLeft");
        Assert.Equal(left, quantity.ValueKind == JsonValueKind.Null ? null : quantity.GetInt32());
    }
}
