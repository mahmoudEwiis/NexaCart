using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Users;
using NexaCart.Domain.Catalog;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public sealed class ProductTests(ApiFactory factory) : AuthTestBase(factory), IAsyncLifetime
{
    private const string Path = "/api/v1/admin/products";
    private const string Attributes = "/api/v1/admin/product-attributes";

    private string _token = "";

    public async ValueTask InitializeAsync() => _token = (await SignInAsAsync(Roles.ProductManager)).AccessToken;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Product_is_saved_with_its_variants_brand_and_categories()
    {
        var (color, size) = (await CreateIdAsync(Attributes), await CreateIdAsync(Attributes));
        var brandId = await CreateIdAsync("/api/v1/admin/brands");
        var categoryId = await CreateIdAsync("/api/v1/admin/categories");
        var (name, sku) = (NewName(), NewName());

        var created = await CreateAsync(new
        {
            name = $" {name} ",
            nameAr = "تيشيرت",
            metaTitle = "T-shirt",
            brandId,
            categoryIds = new[] { categoryId, categoryId },
            variants = new[]
            {
                Variant($"{sku}-m", 250.5m, (size, "M", null), (color, "Black", "أسود")),
                Variant($"{sku}-s", 200, (size, "S", null), (color, "Black", "أسود"))
            }
        });

        Assert.Equal(HttpStatusCode.Created, created.Status);
        Assert.Equal(name, created.Data.GetProperty("name").GetString());
        Assert.Equal(name.ToLowerInvariant(), created.Data.GetProperty("slug").GetString());
        Assert.False(created.Data.GetProperty("isPublished").GetBoolean());
        Assert.Equal(brandId, Id(created.Data.GetProperty("brand")));
        Assert.Equal([categoryId], created.Data.GetProperty("categories").EnumerateArray().Select(Id));

        // The variants stay in the order they were sent.
        Assert.Equal([$"{sku}-M".ToUpperInvariant(), $"{sku}-S".ToUpperInvariant()], Skus(created));
        var first = Variants(created)[0];
        Assert.Equal(250.5m, first.GetProperty("price").GetDecimal());
        var black = first.GetProperty("attributes").EnumerateArray()
            .Single(value => value.GetProperty("attributeId").GetGuid() == color);
        Assert.Equal("Black", black.GetProperty("value").GetString());
        Assert.Equal("أسود", black.GetProperty("valueAr").GetString());

        var read = await GetAsync($"{Path}/{Id(created)}", _token);
        Assert.Equal(created.Data.GetRawText(), read.Data.GetRawText());
    }

    [Fact]
    public async Task Update_changes_adds_and_deletes_variants()
    {
        var size = await CreateIdAsync(Attributes);
        var sku = NewName();
        var created = await CreateAsync(new
        {
            name = NewName(),
            variants = new[] { Variant($"{sku}-S", 100, (size, "S", null)), Variant($"{sku}-M", 100, (size, "M", null)) }
        });
        var kept = Id(Variants(created)[1]);

        var updated = await UpdateAsync(created, new object[]
        {
            Variant($"{sku}-L", 130, (size, "L", null)),
            Variant($"{sku}-M", 120, kept, (size, "Medium", null))
        });

        Assert.Equal(HttpStatusCode.OK, updated.Status);
        Assert.Equal([$"{sku}-L", $"{sku}-M"], Skus(updated));
        var medium = Variants(updated)[1];
        Assert.Equal(kept, Id(medium));
        Assert.Equal(120, medium.GetProperty("price").GetDecimal());
        Assert.Equal("Medium", medium.GetProperty("attributes")[0].GetProperty("value").GetString());

        // The SKU of the deleted variant is free again, also within one request.
        var reused = await UpdateAsync(updated, new object[] { Variant($"{sku}-M", 90, (size, "XL", null)) });
        Assert.Equal([$"{sku}-M"], Skus(reused));
        Assert.NotEqual(kept, Id(Variants(reused)[0]));
    }

    [Fact]
    public async Task Variants_can_swap_their_skus()
    {
        var size = await CreateIdAsync(Attributes);
        var sku = NewName();
        var created = await CreateAsync(new
        {
            name = NewName(),
            variants = new[] { Variant($"{sku}-S", 100, (size, "S", null)), Variant($"{sku}-M", 100, (size, "M", null)) }
        });
        var (small, medium) = (Id(Variants(created)[0]), Id(Variants(created)[1]));

        var updated = await UpdateAsync(created, new object[]
        {
            Variant($"{sku}-M", 100, small, (size, "S", null)),
            Variant($"{sku}-S", 100, medium, (size, "M", null))
        });

        Assert.Equal([$"{sku}-M", $"{sku}-S"], Skus(updated));
        Assert.Equal([small, medium], Variants(updated).Select(Id));
    }

    [Fact]
    public async Task Sku_is_unique_in_the_whole_store()
    {
        var sku = NewName();
        await CreateAsync(Simple(sku));
        var other = await CreateAsync(Simple(NewName()));

        var created = await CreateAsync(Simple(sku.ToLowerInvariant()));
        AssertError(created, HttpStatusCode.Conflict, "sku_taken");
        Assert.Contains(sku, Message(created), StringComparison.Ordinal);
        Assert.Equal("variants[0].sku", created.Body.GetProperty("errors")[0].GetProperty("field").GetString());
        AssertError(
            await UpdateAsync(other, new object[] { Variant(sku, 100, Id(Variants(other)[0])) }),
            HttpStatusCode.Conflict,
            "sku_taken");
    }

    [Fact]
    public async Task Same_sku_added_at_the_same_moment_is_saved_once()
    {
        var sku = NewName();

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => CreateAsync(Simple(sku))));

        Assert.Single(results, result => result.Status == HttpStatusCode.Created);
        Assert.All(
            results.Where(result => result.Status != HttpStatusCode.Created),
            result => AssertError(result, HttpStatusCode.Conflict, "sku_taken"));
    }

    [Fact]
    public async Task Update_never_overwrites_the_changes_of_someone_else()
    {
        var created = await CreateAsync(Simple(NewName()));
        var variants = new object[] { Variant(NewName(), 100, Id(Variants(created)[0])) };

        // All of them read the same version.
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => UpdateAsync(created, variants)));

        Assert.Single(results, result => result.Status == HttpStatusCode.OK);
        Assert.All(
            results.Where(result => result.Status != HttpStatusCode.OK),
            result => AssertError(result, HttpStatusCode.Conflict, "product_changed"));
        AssertError(await UpdateAsync(created, variants), HttpStatusCode.Conflict, "product_changed");
    }

    [Fact]
    public async Task Rules_across_variants_are_checked()
    {
        var size = await CreateIdAsync(Attributes);
        var other = await CreateAsync(Simple(NewName()));

        await AssertRuleAsync("duplicate_variant", Variant(NewName(), 1), Variant(NewName(), 1));
        await AssertRuleAsync(
            "variant_attributes_mismatch", Variant(NewName(), 1), Variant(NewName(), 1, (size, "S", null)));
        await AssertRuleAsync("attribute_not_found", Variant(NewName(), 1, (Guid.NewGuid(), "S", null)));
        await AssertRuleAsync("variant_not_found", Variant(NewName(), 1, Id(Variants(other)[0])));

        AssertError(
            await CreateAsync(new { name = NewName(), brandId = Guid.NewGuid(), variants = new[] { Variant(NewName(), 1) } }),
            HttpStatusCode.UnprocessableEntity,
            "brand_not_found");
        AssertError(
            await CreateAsync(new
            {
                name = NewName(),
                categoryIds = new[] { Guid.NewGuid() },
                variants = new[] { Variant(NewName(), 1) }
            }),
            HttpStatusCode.UnprocessableEntity,
            "category_not_found");
    }

    [Fact]
    public async Task Invalid_values_are_rejected_per_field()
    {
        AssertFields(await CreateAsync(new { name = "Mug" }), "variants");
        AssertFields(await CreateAsync(new { name = "Mug", variants = new object?[] { null } }), "variants[0]");
        AssertFields(
            await CreateAsync(new { name = "Mug", variants = (object?)null, categoryIds = (object?)null }),
            "categoryIds",
            "variants");
        AssertFields(
            await CreateAsync(new
            {
                name = "Mug",
                variants = new[]
                {
                    new
                    {
                        sku = "NOT A SKU",
                        price = 10.555m,
                        compareAtPrice = 5,
                        attributes = new[] { new { attributeId = Guid.NewGuid(), value = "" } }
                    }
                }
            }),
            "variants[0].attributes[0].value",
            "variants[0].compareAtPrice",
            "variants[0].price",
            "variants[0].sku");

        var created = await CreateAsync(Simple(NewName()));
        AssertFields(
            await SendToAsync(HttpMethod.Put, $"{Path}/{Id(created)}", _token, Simple(NewName())), "version");
    }

    [Fact]
    public async Task Status_changes_only_what_is_sent()
    {
        var id = Id(await CreateAsync(Simple(NewName())));

        var published = await SetStatusAsync(id, new { isPublished = true });
        Assert.True(published.Data.GetProperty("isPublished").GetBoolean());
        Assert.True(published.Data.GetProperty("isActive").GetBoolean());

        var archived = await SetStatusAsync(id, new { isActive = false });
        Assert.True(archived.Data.GetProperty("isPublished").GetBoolean());
        Assert.False(archived.Data.GetProperty("isActive").GetBoolean());

        var unavailable = await CreateAsync(new
        {
            name = NewName(),
            variants = new[] { new { sku = NewName(), price = 1, isActive = false } }
        });
        AssertError(
            await SetStatusAsync(Id(unavailable), new { isPublished = true }),
            HttpStatusCode.UnprocessableEntity,
            "no_active_variant");
        AssertError(
            await SetStatusAsync(Guid.NewGuid(), new { isPublished = true }),
            HttpStatusCode.NotFound,
            "product_not_found");
    }

    [Fact]
    public async Task List_can_be_filtered()
    {
        var parentId = await CreateIdAsync("/api/v1/admin/categories");
        var categoryId = Id(await SendToAsync(
            HttpMethod.Post, "/api/v1/admin/categories", _token, new { name = NewName(), parentId }));
        var brandId = await CreateIdAsync("/api/v1/admin/brands");
        var size = await CreateIdAsync(Attributes);
        var (name, sku) = (NewName(), NewName());
        var id = Id(await CreateAsync(new
        {
            name,
            nameAr = $"كوباية {name}",
            brandId,
            categoryIds = new[] { categoryId },
            isPublished = true,
            variants = new[] { Variant(sku, 50, (size, "S", null)), Variant($"{sku}-L", 80, (size, "L", null)) }
        }));

        foreach (var query in new[]
        {
            $"search={name[..20]}", $"search={sku.ToLowerInvariant()}", $"search=كوباية {name}",
            $"categoryId={categoryId}", $"categoryId={parentId}",
            $"brandId={brandId}&isActive=true&isPublished=true"
        })
        {
            var found = Assert.Single(await ListAsync(query));
            Assert.Equal(id, Id(found));
            Assert.Equal(2, found.GetProperty("variantCount").GetInt32());
            Assert.Equal(50, found.GetProperty("minPrice").GetDecimal());
            Assert.Equal(80, found.GetProperty("maxPrice").GetDecimal());
            Assert.Equal(brandId, Id(found.GetProperty("brand")));
        }

        Assert.Empty(await ListAsync($"brandId={brandId}&isPublished=false"));
        Assert.Empty(await ListAsync($"brandId={brandId}&isActive=false"));
        Assert.Empty(await ListAsync($"brandId={brandId}&search=%25"));
    }

    [Fact]
    public async Task List_says_how_much_can_be_sold()
    {
        var inventory = (await SignInAsAsync(Roles.InventoryManager)).AccessToken;
        var size = await CreateIdAsync(Attributes);
        var sku = NewName();
        var variants = Variants(await CreateAsync(new
        {
            name = NewName(),
            variants = new[] { Variant(sku, 50, (size, "S", null)), Variant($"{sku}-L", 80, (size, "L", null)) }
        }));

        await AssertStockAsync(0, "OutOfStock");
        await ReceiveAsync(variants[0], 3);
        await AssertStockAsync(3, "LowStock");
        await ReceiveAsync(variants[1], 20);
        await AssertStockAsync(23, "InStock");

        // What isn't sold any more doesn't count.
        await WithDatabaseAsync(db => db.Set<ProductVariant>()
            .Where(variant => variant.Id == Id(variants[1]))
            .ExecuteUpdateAsync(set => set.SetProperty(variant => variant.IsActive, false), Cancellation));
        await AssertStockAsync(3, "LowStock");

        async Task AssertStockAsync(int available, string status)
        {
            var found = Assert.Single(await ListAsync($"search={sku}"));
            Assert.Equal(available, found.GetProperty("available").GetInt32());
            Assert.Equal(status, found.GetProperty("stockStatus").GetString());
        }

        async Task ReceiveAsync(JsonElement variant, int quantity) => Assert.Equal(
            HttpStatusCode.OK,
            (await SendToAsync(
                HttpMethod.Post,
                "/api/v1/admin/inventory/adjustments",
                inventory,
                new { variantId = Id(variant), type = "StockReceived", quantity })).Status);
    }

    [Fact]
    public async Task Used_brand_category_and_attribute_can_not_be_deleted()
    {
        var brand = $"/api/v1/admin/brands/{await CreateIdAsync("/api/v1/admin/brands")}";
        var category = $"/api/v1/admin/categories/{await CreateIdAsync("/api/v1/admin/categories")}";
        var attribute = $"{Attributes}/{await CreateIdAsync(Attributes)}";
        static Guid IdOf(string path) => Guid.Parse(path.Split('/')[^1]);
        var id = Id(await CreateAsync(new
        {
            name = NewName(),
            brandId = IdOf(brand),
            categoryIds = new[] { IdOf(category) },
            variants = new[] { Variant(NewName(), 1, (IdOf(attribute), "S", null)) }
        }));

        AssertError(await DeleteAsync(brand), HttpStatusCode.Conflict, "brand_has_products");
        AssertError(await DeleteAsync(category), HttpStatusCode.Conflict, "category_has_products");
        AssertError(await DeleteAsync(attribute), HttpStatusCode.Conflict, "attribute_in_use");

        Assert.Equal(HttpStatusCode.NoContent, (await DeleteAsync($"{Path}/{id}")).Status);
        AssertError(await GetAsync($"{Path}/{id}", _token), HttpStatusCode.NotFound, "product_not_found");
        await WithDatabaseAsync(async db => Assert.Equal(1, await db.AuditLogs.CountAsync(
            entry => entry.Action == "product.deleted" && entry.EntityId == $"{id}", Cancellation)));

        foreach (var path in new[] { brand, category, attribute })
        {
            Assert.Equal(HttpStatusCode.NoContent, (await DeleteAsync(path)).Status);
        }
    }

    [Fact]
    public async Task Attribute_can_be_renamed_but_its_name_is_unique()
    {
        var (first, second) = (NewName(), NewName());
        var id = Id(await SendToAsync(HttpMethod.Post, Attributes, _token, new { name = first }));
        await SendToAsync(HttpMethod.Post, Attributes, _token, new { name = second });

        var renamed = await SendToAsync(
            HttpMethod.Put, $"{Attributes}/{id}", _token, new { name = first, nameAr = "اللون" });
        Assert.Equal("اللون", renamed.Data.GetProperty("nameAr").GetString());
        AssertError(
            await SendToAsync(HttpMethod.Put, $"{Attributes}/{id}", _token, new { name = second }),
            HttpStatusCode.Conflict,
            "attribute_name_taken");
    }

    [Fact]
    public async Task Inventory_staff_can_only_read_products()
    {
        var inventory = (await SignInAsAsync(Roles.InventoryManager)).AccessToken;

        Assert.Equal(HttpStatusCode.OK, (await GetAsync(Path, inventory)).Status);
        AssertError(
            await SendToAsync(HttpMethod.Post, Path, inventory, Simple(NewName())),
            HttpStatusCode.Forbidden,
            "forbidden");
        AssertError(await GetAsync(Path, accessToken: null), HttpStatusCode.Unauthorized, "unauthorized");
    }

    [Fact]
    public async Task Long_name_gets_a_slug_that_fits()
    {
        var name = $"{NewName()} {string.Join(' ', Enumerable.Repeat("long", 30))}";

        var slugs = new List<string>();
        for (var copy = 0; copy < 2; copy++)
        {
            var created = await CreateAsync(new { name, variants = new[] { Variant(NewName(), 1) } });
            slugs.Add(created.Data.GetProperty("slug").GetString()!);
        }

        Assert.True(slugs[0].Length <= 100);
        Assert.Equal($"{slugs[0]}-2", slugs[1]);
    }

    // The tests share one database, so every name and SKU is new.
    private static string NewName() => $"P{Guid.NewGuid():N}".ToUpperInvariant();

    private static object Simple(string sku) => new { name = NewName(), variants = new[] { Variant(sku, 100) } };

    private static object Variant(
        string sku, decimal price, params (Guid Id, string Value, string? ValueAr)[] attributes) =>
        Variant(sku, price, null, attributes);

    private static object Variant(
        string sku, decimal price, Guid? id, params (Guid Id, string Value, string? ValueAr)[] attributes) => new
        {
            id,
            sku,
            price,
            attributes = attributes.Select(value => new { attributeId = value.Id, value = value.Value, valueAr = value.ValueAr })
        };

    private async Task<Guid> CreateIdAsync(string path) =>
        Id(await SendToAsync(HttpMethod.Post, path, _token, new { name = NewName() }));

    private Task<AuthResult> CreateAsync(object product) => SendToAsync(HttpMethod.Post, Path, _token, product);

    private Task<AuthResult> UpdateAsync(AuthResult read, object[] variants) => SendToAsync(
        HttpMethod.Put,
        $"{Path}/{Id(read)}",
        _token,
        new { name = "Updated", version = read.Data.GetProperty("version").GetString(), variants });

    private Task<AuthResult> SetStatusAsync(Guid id, object status) =>
        SendToAsync(HttpMethod.Patch, $"{Path}/{id}/status", _token, status);

    private Task<AuthResult> DeleteAsync(string path) => SendToAsync(HttpMethod.Delete, path, _token);

    private async Task<List<JsonElement>> ListAsync(string query)
    {
        var result = await GetAsync($"{Path}?{query}", _token);
        Assert.Equal(HttpStatusCode.OK, result.Status);
        return [.. result.Data.GetProperty("items").EnumerateArray()];
    }

    private async Task AssertRuleAsync(string code, params object[] variants)
    {
        var product = await CreateAsync(Simple(NewName()));
        AssertError(await UpdateAsync(product, variants), HttpStatusCode.UnprocessableEntity, code);
    }

    private static Guid Id(AuthResult result) => Id(result.Data);

    private static List<JsonElement> Variants(AuthResult result) =>
        [.. result.Data.GetProperty("variants").EnumerateArray()];

    private static IEnumerable<string> Skus(AuthResult result) =>
        Variants(result).Select(variant => variant.GetProperty("sku").GetString()!);

    private static void AssertFields(AuthResult result, params string[] fields)
    {
        AssertError(result, HttpStatusCode.BadRequest, "validation_failed");
        Assert.Equal(fields, result.Body.GetProperty("errors").EnumerateArray()
            .Select(error => error.GetProperty("field").GetString()!).Distinct().Order(StringComparer.Ordinal));
    }
}
