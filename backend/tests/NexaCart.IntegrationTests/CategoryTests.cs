using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Users;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public sealed class CategoryTests(ApiFactory factory) : AuthTestBase(factory), IAsyncLifetime
{
    private const string Path = "/api/v1/admin/categories";

    private string _token = "";

    public async ValueTask InitializeAsync() => _token = (await SignInAsAsync(Roles.ProductManager)).AccessToken;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Created_category_gets_a_slug_from_its_name()
    {
        var name = NewName();

        var created = await CreateAsync(new { name = $" {name} ", nameAr = "موبايلات", description = " " });

        Assert.Equal(HttpStatusCode.Created, created.Status);
        Assert.Equal(name, created.Data.GetProperty("name").GetString());
        Assert.Equal("موبايلات", created.Data.GetProperty("nameAr").GetString());
        Assert.Equal(name.ToLowerInvariant(), Slug(created));
        Assert.Equal(JsonValueKind.Null, created.Data.GetProperty("description").ValueKind);
        Assert.True(created.Data.GetProperty("isActive").GetBoolean());
        var read = await GetAsync($"{Path}/{Id(created)}", _token);
        Assert.Equal(created.Data.GetRawText(), read.Data.GetRawText());
    }

    [Fact]
    public async Task Same_name_gets_a_numbered_slug_but_a_chosen_slug_must_be_free()
    {
        var name = NewName();
        var slug = Slug(await CreateAsync(new { name }));

        Assert.Equal($"{slug}-2", Slug(await CreateAsync(new { name })));
        Assert.Equal($"{slug}-3", Slug(await CreateAsync(new { name })));
        AssertError(await CreateAsync(new { name = NewName(), slug }), HttpStatusCode.Conflict, "slug_taken");
    }

    [Fact]
    public async Task Renaming_keeps_the_slug_until_a_new_one_is_sent()
    {
        var created = await CreateAsync(new { name = NewName() });
        var newSlug = NewName().ToLowerInvariant();

        var renamed = await UpdateAsync(Id(created), new { name = "Renamed" });
        Assert.Equal("Renamed", renamed.Data.GetProperty("name").GetString());
        Assert.Equal(Slug(created), Slug(renamed));

        Assert.Equal(newSlug, Slug(await UpdateAsync(Id(created), new { name = "Renamed", slug = newSlug })));
        // Sending its own slug again is not a conflict.
        Assert.Equal(
            HttpStatusCode.OK, (await UpdateAsync(Id(created), new { name = "Renamed", slug = newSlug })).Status);
    }

    [Fact]
    public async Task Invalid_values_are_rejected_per_field()
    {
        AssertFields(await CreateAsync(new { displayOrder = -1 }), "displayOrder", "name");
        AssertFields(await CreateAsync(new { name = "Shoes", slug = "Not a slug" }), "slug");

        var arabicOnly = await CreateAsync(new { name = "موبايلات" });
        AssertFields(arabicOnly, "slug");
        Assert.Equal("slug_required", arabicOnly.Body.GetProperty("errors")[0].GetProperty("code").GetString());
    }

    [Fact]
    public async Task Store_shows_the_active_tree_in_display_order()
    {
        var root = Id(await CreateAsync(new { name = NewName() }));
        var second = Id(await CreateAsync(new { name = NewName(), parentId = root, displayOrder = 2 }));
        var first = Id(await CreateAsync(new { name = NewName(), parentId = root, displayOrder = 1 }));
        var hidden = Id(await CreateAsync(new { name = NewName(), parentId = root, isActive = false }));
        var belowHidden = Id(await CreateAsync(new { name = NewName(), parentId = hidden }));

        var store = await GetAsync("/api/v1/categories", accessToken: null);

        var tree = store.Data.EnumerateArray().Single(category => category.GetProperty("id").GetGuid() == root);
        Assert.Equal([first, second], Ids(tree.GetProperty("children")));
        Assert.DoesNotContain(belowHidden, Ids(store.Data));

        var all = Ids((await GetAsync(Path, _token)).Data).ToHashSet();
        Assert.All([root, first, second, hidden, belowHidden], id => Assert.Contains(id, all));
    }

    [Fact]
    public async Task Category_can_not_be_moved_below_itself()
    {
        var root = Id(await CreateAsync(new { name = NewName() }));
        var child = Id(await CreateAsync(new { name = NewName(), parentId = root }));

        foreach (var parentId in new[] { root, child })
        {
            AssertError(
                await UpdateAsync(root, new { name = "Moved", parentId }),
                HttpStatusCode.UnprocessableEntity,
                "category_cycle");
        }

        AssertError(
            await CreateAsync(new { name = NewName(), parentId = Guid.NewGuid() }),
            HttpStatusCode.UnprocessableEntity,
            "parent_not_found");
    }

    [Fact]
    public async Task Moves_at_the_same_moment_never_leave_a_circle()
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var first = Id(await CreateAsync(new { name = NewName() }));
            var second = Id(await CreateAsync(new { name = NewName() }));

            var moves = await Task.WhenAll(
                UpdateAsync(first, new { name = "First", parentId = second }),
                UpdateAsync(second, new { name = "Second", parentId = first }));

            Assert.Single(moves, move => move.Status == HttpStatusCode.OK);
            AssertError(
                moves.Single(move => move.Status != HttpStatusCode.OK),
                HttpStatusCode.UnprocessableEntity,
                "category_cycle");
        }
    }

    [Fact]
    public async Task Only_a_category_without_subcategories_can_be_deleted()
    {
        var root = Id(await CreateAsync(new { name = NewName() }));
        var child = Id(await CreateAsync(new { name = NewName(), parentId = root }));

        AssertError(await DeleteAsync(root), HttpStatusCode.Conflict, "category_has_children");
        Assert.Equal(HttpStatusCode.NoContent, (await DeleteAsync(child)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await DeleteAsync(root)).Status);
        AssertError(await DeleteAsync(root), HttpStatusCode.NotFound, "category_not_found");
        AssertError(
            await UpdateAsync(root, new { name = "Gone" }), HttpStatusCode.NotFound, "category_not_found");

        await WithDatabaseAsync(async db => Assert.Equal(1, await db.AuditLogs.CountAsync(
            entry => entry.Action == "category.deleted" && entry.EntityId == $"{root}", Cancellation)));
    }

    [Fact]
    public async Task Only_product_staff_can_manage_categories()
    {
        var orders = (await SignInAsAsync(Roles.OrderManager)).AccessToken;

        AssertError(await GetAsync(Path, orders), HttpStatusCode.Forbidden, "forbidden");
        AssertError(
            await SendToAsync(HttpMethod.Post, Path, orders, new { name = NewName() }),
            HttpStatusCode.Forbidden,
            "forbidden");
    }

    [Fact]
    public async Task Employees_who_only_read_products_can_list_the_categories_and_brands()
    {
        var inventory = (await SignInAsAsync(Roles.InventoryManager)).AccessToken;
        var id = Id(await CreateAsync(new { name = NewName() }));

        Assert.Equal(HttpStatusCode.OK, (await GetAsync(Path, inventory)).Status);
        Assert.Equal(HttpStatusCode.OK, (await GetAsync("/api/v1/admin/brands", inventory)).Status);
        AssertError(await GetAsync($"{Path}/{id}", inventory), HttpStatusCode.Forbidden, "forbidden");
        AssertError(
            await SendToAsync(HttpMethod.Delete, $"{Path}/{id}", inventory), HttpStatusCode.Forbidden, "forbidden");
    }

    // The tests share one database, so every name is new.
    private static string NewName() => $"C{Guid.NewGuid():N}";

    private Task<AuthResult> CreateAsync(object category) => SendToAsync(HttpMethod.Post, Path, _token, category);

    private Task<AuthResult> UpdateAsync(Guid id, object category) =>
        SendToAsync(HttpMethod.Put, $"{Path}/{id}", _token, category);

    private Task<AuthResult> DeleteAsync(Guid id) => SendToAsync(HttpMethod.Delete, $"{Path}/{id}", _token);

    private static Guid Id(AuthResult result) => result.Data.GetProperty("id").GetGuid();

    private static string Slug(AuthResult result) => result.Data.GetProperty("slug").GetString()!;

    private static IEnumerable<Guid> Ids(JsonElement categories) =>
        categories.EnumerateArray().Select(category => category.GetProperty("id").GetGuid());

    private static void AssertFields(AuthResult result, params string[] fields)
    {
        AssertError(result, HttpStatusCode.BadRequest, "validation_failed");
        Assert.Equal(fields, result.Body.GetProperty("errors").EnumerateArray()
            .Select(error => error.GetProperty("field").GetString()!).Order());
    }
}
