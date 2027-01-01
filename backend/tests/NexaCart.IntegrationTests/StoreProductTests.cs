using System.Net;
using System.Text.Json;
using NexaCart.Application.Users;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

/// <summary>Adds products as an employee and reads them as a visitor.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class StoreProductTests(ApiFactory factory) : AuthTestBase(factory), IAsyncLifetime
{
    private const string Products = "/api/v1/products";

    private string _token = "";

    public async ValueTask InitializeAsync() => _token = (await SignInAsAsync(Roles.ProductManager)).AccessToken;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Only_published_active_products_are_shown()
    {
        var brandId = await AddBrandAsync();
        var shown = await AddProductAsync(new { brandId });
        var draft = await AddProductAsync(new { brandId, isPublished = false });
        var archived = await AddProductAsync(new { brandId, isActive = false });

        Assert.Equal([shown], await ListIdsAsync($"brandIds={brandId}"));
        Assert.Equal(HttpStatusCode.OK, (await ReadAsync($"{shown}")).Status);
        foreach (var hidden in new[] { draft, archived })
        {
            AssertError(await ReadAsync($"{hidden}"), HttpStatusCode.NotFound, "product_not_found");
            AssertError(await ReadAsync($"{hidden}/related"), HttpStatusCode.NotFound, "product_not_found");
        }
    }

    [Fact]
    public async Task Details_leave_out_what_customers_must_not_see()
    {
        var size = Id(await AddAsync("product-attributes", new { name = NewWord() }));
        var category = await AddCategoryAsync();
        var hidden = await AddCategoryAsync(isActive: false);
        var belowHidden = await AddCategoryAsync(hidden);
        var brandId = await AddBrandAsync();
        var slug = NewWord();
        object Variant(string value, decimal price, bool isActive = true) =>
            new { sku = NewWord(), price, isActive, attributes = new[] { new { attributeId = size, value } } };
        var id = await AddProductAsync(new
        {
            slug,
            brandId,
            description = "Soft",
            categoryIds = new[] { category, hidden, belowHidden },
            variants = new[] { Variant("M", 20), Variant("S", 10, isActive: false), Variant("L", 30) }
        });

        var details = (await ReadAsync($"slug/{slug}")).Data;

        Assert.Equal(id, Id(details));
        Assert.Equal("Soft", details.GetProperty("description").GetString());
        Assert.Equal(brandId, Id(details.GetProperty("brand")));
        Assert.Equal([category], Ids(details.GetProperty("categories")));
        Assert.Equal(["M", "L"], details.GetProperty("variants").EnumerateArray()
            .Select(variant => variant.GetProperty("attributes")[0].GetProperty("value").GetString()!));
        Assert.Equal(details.GetRawText(), (await ReadAsync($"{id}")).Data.GetRawText());

        // The hidden variant doesn't count for the price either.
        var listed = Assert.Single(await ListAsync($"brandIds={brandId}"));
        Assert.Equal(20, listed.GetProperty("price").GetDecimal());
        Assert.Equal(30, listed.GetProperty("maxPrice").GetDecimal());
        Assert.Empty(await ListAsync($"brandIds={brandId}&maxPrice=15"));

        // A hidden brand disappears, but its products can still be sold.
        await SendToAsync(HttpMethod.Put, $"/api/v1/admin/brands/{brandId}", _token, new { name = NewWord(), isActive = false });
        Assert.Equal(JsonValueKind.Null, (await ReadAsync($"{id}")).Data.GetProperty("brand").ValueKind);
        Assert.Empty(await ListAsync($"brandIds={brandId}"));
        AssertError(await ReadAsync("slug/no-such-product"), HttpStatusCode.NotFound, "product_not_found");
    }

    [Fact]
    public async Task Category_includes_its_visible_subcategories()
    {
        var root = await AddCategoryAsync();
        var child = await AddCategoryAsync(root);
        var hidden = await AddCategoryAsync(root, isActive: false);
        var belowHidden = await AddCategoryAsync(hidden);
        var inRoot = await AddProductAsync(new { categoryIds = new[] { root } });
        var inBoth = await AddProductAsync(new { categoryIds = new[] { root, child } });
        await AddProductAsync(new { categoryIds = new[] { belowHidden } });

        Assert.Equal([inBoth, inRoot], await ListIdsAsync($"categoryId={root}"));
        Assert.Equal([inBoth], await ListIdsAsync($"categoryId={child}"));
        Assert.Empty(await ListIdsAsync($"categoryId={hidden}"));
        Assert.Empty(await ListIdsAsync($"categoryId={belowHidden}"));
        Assert.Empty(await ListIdsAsync($"categoryId={Guid.NewGuid()}"));
    }

    [Fact]
    public async Task Price_filters_and_sorting_work_together()
    {
        var (first, second) = (await AddBrandAsync(), await AddBrandAsync());
        var cheap = await AddProductAsync(new { brandId = first, variants = Priced(50) });
        var reduced = await AddProductAsync(new { brandId = first, variants = Priced(80, 100) });
        var costly = await AddProductAsync(new { brandId = second, variants = Priced(200.5m) });
        var brands = $"brandIds={first}&brandIds={second}";

        Assert.Equal([costly, reduced, cheap], await ListIdsAsync(brands));
        Assert.Equal([cheap, reduced, costly], await ListIdsAsync($"{brands}&sort=priceAsc"));
        Assert.Equal([costly, reduced, cheap], await ListIdsAsync($"{brands}&sort=PriceDesc"));
        Assert.Equal([cheap, reduced], await ListIdsAsync($"{brands}&sort=priceAsc&minPrice=50&maxPrice=80"));
        Assert.Equal([costly], await ListIdsAsync($"{brands}&minPrice=200.5"));
        Assert.Equal([cheap, reduced], await ListIdsAsync($"brandIds={first}&sort=priceAsc"));

        var sale = Assert.Single(await ListAsync($"{brands}&onSale=true"));
        Assert.Equal(reduced, Id(sale));
        Assert.Equal(100, sale.GetProperty("compareAtPrice").GetDecimal());
    }

    [Fact]
    public async Task Pages_do_not_overlap()
    {
        var brandId = await AddBrandAsync();
        var ids = new List<Guid>();
        for (var number = 0; number < 5; number++)
        {
            ids.Add(await AddProductAsync(new { brandId, variants = Priced(10) }));
        }

        // The same price everywhere, so only the id decides.
        var pages = new List<Guid>();
        for (var page = 1; page <= 3; page++)
        {
            pages.AddRange(await ListIdsAsync($"brandIds={brandId}&sort=priceAsc&pageSize=2&page={page}"));
        }

        Assert.Equal(ids.AsEnumerable().Reverse(), pages);
        var data = (await ReadAsync($"?brandIds={brandId}&pageSize=2")).Data;
        Assert.Equal(5, data.GetProperty("totalCount").GetInt32());
        Assert.Equal(3, data.GetProperty("totalPages").GetInt32());
    }

    [Fact]
    public async Task Search_needs_every_word_and_puts_names_first()
    {
        var (word, other, sku) = (NewWord(), NewWord(), NewWord());
        var brandId = Id(await AddAsync("brands", new { name = $"Brand {other}" }));
        var byName = await AddProductAsync(new { name = $"Shirt {word}", brandId, variants = new[] { new { sku, price = 1 } } });
        var byDescription = await AddProductAsync(new { description = $"Goes with {word}." });

        Assert.Equal([byName, byDescription], await ListIdsAsync($"search={word.ToUpperInvariant()}"));
        Assert.Equal([byName], await ListIdsAsync($"search={other} {word}"));
        Assert.Equal([byName], await ListIdsAsync($"search={sku}"));
        Assert.Empty(await ListIdsAsync($"search={word} {NewWord()}"));
    }

    [Theory]
    [InlineData("أحذية مريحة", "احذيه مُريـحه")]
    [InlineData("كرسي إلى المكتب", "كرسى الي")]
    [InlineData("Café crème", "cafe CREME")]
    [InlineData("100% cotton [new]", "100% [new]")]
    public async Task Search_accepts_other_spellings(string name, string search)
    {
        var word = NewWord();
        var id = await AddProductAsync(new { name = $"{word} {name}", nameAr = name });

        Assert.Equal([id], await ListIdsAsync($"search={Uri.EscapeDataString($"{word} {search}")}"));
    }

    [Fact]
    public async Task Wildcards_are_ordinary_characters()
    {
        var word = NewWord();
        await AddProductAsync(new { name = $"{word} plain" });

        foreach (var search in new[] { "%", "_", "[a-z]" })
        {
            Assert.Empty(await ListIdsAsync($"search={Uri.EscapeDataString($"{word} {search}")}"));
        }
    }

    [Fact]
    public async Task Related_products_share_a_category()
    {
        var (first, second) = (await AddCategoryAsync(), await AddCategoryAsync());
        var product = await AddProductAsync(new { categoryIds = new[] { first, second } });
        var closest = await AddProductAsync(new { categoryIds = new[] { first, second } });
        var close = await AddProductAsync(new { categoryIds = new[] { second } });
        await AddProductAsync(new { categoryIds = new[] { first }, isPublished = false });
        var alone = await AddProductAsync(new { });

        Assert.Equal([closest, close], Ids((await ReadAsync($"{product}/related")).Data));
        Assert.Empty(Ids((await ReadAsync($"{alone}/related")).Data));
    }

    [Theory]
    [InlineData("minPrice=-1", "minPrice")]
    [InlineData("minPrice=10&maxPrice=5", "maxPrice")]
    [InlineData("sort=cheapest", "sort")]
    [InlineData("pageSize=101", "pageSize")]
    public async Task Invalid_filters_are_rejected(string query, string field)
    {
        var result = await ReadAsync($"?{query}");

        AssertError(result, HttpStatusCode.BadRequest, "validation_failed");
        var error = Assert.Single(result.Body.GetProperty("errors").EnumerateArray());
        Assert.Equal(field, error.GetProperty("field").GetString());
    }

    // The tests share one database, so every name and SKU is new.
    private static string NewWord() => $"s{Guid.NewGuid():N}";

    private sealed record PricedVariant(string Sku, decimal Price, decimal? CompareAtPrice);

    private static PricedVariant[] Priced(decimal price, decimal? compareAtPrice = null) =>
        [new(NewWord(), price, compareAtPrice)];

    private async Task<JsonElement> AddAsync(string kind, object body)
    {
        var result = await SendToAsync(HttpMethod.Post, $"/api/v1/admin/{kind}", _token, body);
        Assert.Equal(HttpStatusCode.Created, result.Status);
        return result.Data;
    }

    private async Task<Guid> AddBrandAsync() => Id(await AddAsync("brands", new { name = NewWord() }));

    private async Task<Guid> AddCategoryAsync(Guid? parentId = null, bool isActive = true) =>
        Id(await AddAsync("categories", new { name = NewWord(), parentId, isActive }));

    /// <summary>Adds a published product with one variant, unless the fields say otherwise.</summary>
    private async Task<Guid> AddProductAsync(object fields)
    {
        var product = new Dictionary<string, object?>
        {
            ["name"] = NewWord(),
            ["isPublished"] = true,
            ["variants"] = Priced(10)
        };
        foreach (var field in fields.GetType().GetProperties())
        {
            product[field.Name] = field.GetValue(fields);
        }

        return Id(await AddAsync("products", product));
    }

    private Task<AuthResult> ReadAsync(string path) =>
        GetAsync(path.StartsWith('?') ? Products + path : $"{Products}/{path}", accessToken: null);

    private async Task<List<JsonElement>> ListAsync(string query)
    {
        var result = await ReadAsync($"?{query}");
        Assert.Equal(HttpStatusCode.OK, result.Status);
        return [.. result.Data.GetProperty("items").EnumerateArray()];
    }

    private async Task<IEnumerable<Guid>> ListIdsAsync(string query) => (await ListAsync(query)).Select(Id);

    private static Guid Id(JsonElement element) => element.GetProperty("id").GetGuid();

    private static IEnumerable<Guid> Ids(JsonElement items) => items.EnumerateArray().Select(Id);
}
