using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Users;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public sealed class CouponTests(ApiFactory factory) : InventoryTestBase(factory)
{
    private const string Coupons = "/api/v1/admin/coupons";

    [Fact]
    public async Task Coupon_can_be_added_and_changed()
    {
        var product = await AddProductAsync("S");
        var categoryId = await AddCategoryAsync();
        var code = NewCode();
        var created = await CreateAsync(new
        {
            code = code.ToLowerInvariant(),
            discountType = "Percentage",
            discountValue = 12.5,
            minimumOrderAmount = 300,
            maximumDiscountAmount = 100,
            startsAt = "2027-01-01T00:00:00+02:00",
            endsAt = "2099-01-01T00:00:00+02:00",
            totalUsageLimit = 50,
            perCustomerUsageLimit = 1,
            productIds = new[] { product.Id, product.Id },
            categoryIds = new[] { categoryId }
        });

        Assert.Equal(HttpStatusCode.Created, created.Status);
        Assert.Equal(code, created.Data.GetProperty("code").GetString());
        Assert.Equal(0, created.Data.GetProperty("usedCount").GetInt32());
        Assert.Equal([product.Id], Ids(created.Data, "products"));
        Assert.Equal([categoryId], Ids(created.Data, "categories"));
        var id = Id(created.Data);
        Assert.Equal(created.Data.GetRawText(), (await GetAsync($"{Coupons}/{id}", Token)).Data.GetRawText());

        await SetUsedCountAsync(id, 7);
        var updated = await UpdateAsync(id, new { code, discountType = "FreeShipping", isActive = false });

        Assert.Equal(HttpStatusCode.OK, updated.Status);
        Assert.Equal("Inactive", updated.Data.GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null, updated.Data.GetProperty("discountValue").ValueKind);
        Assert.Equal(JsonValueKind.Null, updated.Data.GetProperty("endsAt").ValueKind);
        Assert.Empty(Ids(updated.Data, "products"));
        Assert.Empty(Ids(updated.Data, "categories"));
        // Saving never touches what customers did meanwhile.
        Assert.Equal(7, updated.Data.GetProperty("usedCount").GetInt32());
        Assert.Equal(["coupon.created", "coupon.changed"], await GetAuditedActionsAsync(id));

        AssertError(await UpdateAsync(Guid.NewGuid(), Fixed(NewCode())), HttpStatusCode.NotFound, "coupon_not_found");
        AssertError(await GetAsync($"{Coupons}/{Guid.NewGuid()}", Token), HttpStatusCode.NotFound, "coupon_not_found");
    }

    [Fact]
    public async Task Code_is_unique_whatever_its_case()
    {
        var code = NewCode();
        var id = Id((await CreateAsync(Fixed(code))).Data);
        var other = Id((await CreateAsync(Fixed(NewCode()))).Data);

        AssertError(
            await CreateAsync(Fixed(code.ToLowerInvariant())), HttpStatusCode.Conflict, "coupon_code_taken");
        AssertError(await UpdateAsync(other, Fixed(code)), HttpStatusCode.Conflict, "coupon_code_taken");
        Assert.Equal(HttpStatusCode.OK, (await UpdateAsync(id, Fixed(code))).Status);

        var same = Fixed(NewCode());
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => CreateAsync(same)));
        Assert.Single(results, result => result.Status == HttpStatusCode.Created);
        Assert.Equal(7, results.Count(result => result.Status == HttpStatusCode.Conflict));
    }

    [Theory]
    [InlineData("""{ "code": "AB" }""", "code")]
    [InlineData("""{ "code": "10 OFF" }""", "code")]
    [InlineData("""{ "code": "خصم" }""", "code")]
    [InlineData("""{ "discountType": null }""", "discountType")]
    [InlineData("""{ "discountValue": null }""", "discountValue")]
    [InlineData("""{ "discountValue": 0 }""", "discountValue")]
    [InlineData("""{ "discountValue": 100.01 }""", "discountValue")]
    [InlineData("""{ "discountValue": 10.005 }""", "discountValue")]
    [InlineData("""{ "discountType": "FreeShipping" }""", "discountValue")]
    [InlineData("""{ "discountType": "FixedAmount", "maximumDiscountAmount": 5 }""", "maximumDiscountAmount")]
    [InlineData("""{ "minimumOrderAmount": -1 }""", "minimumOrderAmount")]
    [InlineData("""{ "startsAt": "2027-01-02T00:00:00Z", "endsAt": "2027-01-02T00:00:00Z" }""", "endsAt")]
    [InlineData("""{ "totalUsageLimit": 0 }""", "totalUsageLimit")]
    [InlineData("""{ "totalUsageLimit": 2, "perCustomerUsageLimit": 3 }""", "perCustomerUsageLimit")]
    public async Task Impossible_coupons_are_rejected(string changes, string field)
    {
        var coupon = new Dictionary<string, object?>
        {
            ["code"] = NewCode(),
            ["discountType"] = "Percentage",
            ["discountValue"] = 10
        };
        foreach (var change in JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(changes)!)
        {
            coupon[change.Key] = change.Value;
        }

        var result = await CreateAsync(coupon);

        AssertError(result, HttpStatusCode.BadRequest, "validation_failed");
        Assert.All(
            result.Body.GetProperty("errors").EnumerateArray(),
            error => Assert.Equal(field, error.GetProperty("field").GetString()));
    }

    [Fact]
    public async Task Restrictions_have_to_exist_and_stay()
    {
        AssertError(
            await CreateAsync(Fixed(NewCode(), productIds: [Guid.NewGuid()])),
            HttpStatusCode.UnprocessableEntity,
            "product_not_found");
        AssertError(
            await CreateAsync(Fixed(NewCode(), categoryIds: [Guid.NewGuid()])),
            HttpStatusCode.UnprocessableEntity,
            "category_not_found");

        // Without them, the coupon would suddenly be for everything.
        var product = await AddProductAsync("S");
        var categoryId = await AddCategoryAsync();
        var code = NewCode();
        var id = Id((await CreateAsync(Fixed(code, [product.Id], [categoryId]))).Data);
        var (productPath, categoryPath) = ($"{Products}/{product.Id}", $"/api/v1/admin/categories/{categoryId}");
        AssertError(await DeleteAsync(productPath), HttpStatusCode.Conflict, "product_has_coupons");
        AssertError(await DeleteAsync(categoryPath), HttpStatusCode.Conflict, "category_has_coupons");

        await UpdateAsync(id, Fixed(code));
        Assert.Equal(HttpStatusCode.NoContent, (await DeleteAsync(productPath)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await DeleteAsync(categoryPath)).Status);
    }

    [Fact]
    public async Task List_finds_coupons_by_code_and_state()
    {
        var word = NewCode();
        var (past, future) = (DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddDays(2));
        var ids = new Dictionary<string, Guid[]>
        {
            ["Active"] = [await AddAsync("A1"), await AddAsync("A2", past, future, limit: 2, used: 1)],
            ["Inactive"] = [await AddAsync("B", endsAt: past, isActive: false)],
            ["Scheduled"] = [await AddAsync("C", future)],
            ["Expired"] = [await AddAsync("D", endsAt: past, limit: 1, used: 1)],
            ["UsedUp"] = [await AddAsync("E", future, limit: 1, used: 1)]
        };

        foreach (var (state, expected) in ids)
        {
            Assert.Equal(expected.AsEnumerable().Reverse(), await ListIdsAsync($"search={word}&state={state}"));
            // The database and the coupon itself have to agree.
            foreach (var id in expected)
            {
                var coupon = (await GetAsync($"{Coupons}/{id}", Token)).Data;
                Assert.Equal(state, coupon.GetProperty("state").GetString());
            }
        }

        Assert.Equal(6, (await ListIdsAsync($"search={word.ToLowerInvariant()}")).Count);
        var counts = (await GetAsync($"{Coupons}/counts?search={word.ToLowerInvariant()}", Token)).Data;
        Assert.Equal(
            ids.ToDictionary(pair => pair.Key, pair => pair.Value.Length),
            counts.EnumerateObject().ToDictionary(count => count.Name, count => count.Value.GetInt32()));
        // Everything without a search.
        Assert.InRange((await GetAsync($"{Coupons}/counts", Token)).Data.GetProperty("Active").GetInt32(), 2, int.MaxValue);
        Assert.Equal(ids["Expired"], await ListIdsAsync($"search={word}-d"));
        Assert.Equal(HttpStatusCode.BadRequest, (await GetAsync($"{Coupons}?state=Broken", Token)).Status);

        async Task<Guid> AddAsync(
            string suffix,
            DateTimeOffset? startsAt = null,
            DateTimeOffset? endsAt = null,
            int? limit = null,
            int used = 0,
            bool isActive = true)
        {
            var added = await CreateAsync(new
            {
                code = $"{word}-{suffix}",
                discountType = "FixedAmount",
                discountValue = 10,
                startsAt,
                endsAt,
                totalUsageLimit = limit,
                isActive
            });
            await SetUsedCountAsync(Id(added.Data), used);
            return Id(added.Data);
        }
    }

    [Fact]
    public async Task Coupon_is_turned_off_and_on_again()
    {
        var product = await AddProductAsync("S");
        var created = await CreateAsync(Fixed(NewCode(), [product.Id]));
        var id = Id(created.Data);

        var paused = await SetStatusAsync(id, new { isActive = false });
        Assert.Equal(HttpStatusCode.OK, paused.Status);
        Assert.Equal("Inactive", paused.Data.GetProperty("state").GetString());
        // The rest stays as it was.
        Assert.Equal([product.Id], Ids(paused.Data, "products"));
        Assert.Equal(50, paused.Data.GetProperty("discountValue").GetDecimal());

        // Doing it twice changes nothing, and isn't written down twice.
        Assert.Equal(HttpStatusCode.OK, (await SetStatusAsync(id, new { isActive = false })).Status);
        var resumed = await SetStatusAsync(id, new { isActive = true });
        Assert.Equal("Active", resumed.Data.GetProperty("state").GetString());
        Assert.Equal(["coupon.created", "coupon.changed", "coupon.changed"], await GetAuditedActionsAsync(id));

        AssertError(await SetStatusAsync(id, new { }), HttpStatusCode.BadRequest, "validation_failed");
        AssertError(
            await SetStatusAsync(Guid.NewGuid(), new { isActive = true }), HttpStatusCode.NotFound, "coupon_not_found");
    }

    [Fact]
    public async Task Unused_coupon_can_be_deleted()
    {
        var product = await AddProductAsync("S");
        var categoryId = await AddCategoryAsync();
        var code = NewCode();
        var id = Id((await CreateAsync(Fixed(code, [product.Id], [categoryId]))).Data);

        Assert.Equal(HttpStatusCode.NoContent, (await DeleteAsync($"{Coupons}/{id}")).Status);

        AssertError(await GetAsync($"{Coupons}/{id}", Token), HttpStatusCode.NotFound, "coupon_not_found");
        AssertError(await DeleteAsync($"{Coupons}/{id}"), HttpStatusCode.NotFound, "coupon_not_found");
        Assert.Equal(["coupon.created", "coupon.deleted"], await GetAuditedActionsAsync(id));
        // The code is free again, and nothing holds on to the product.
        Assert.Equal(HttpStatusCode.Created, (await CreateAsync(Fixed(code))).Status);
        Assert.Equal(
            HttpStatusCode.NoContent, (await DeleteAsync($"/api/v1/admin/products/{product.Id}")).Status);
    }

    [Fact]
    public async Task Only_employees_with_the_permission_manage_coupons()
    {
        var id = Id((await CreateAsync(Fixed(NewCode()))).Data);
        string[] tokens =
        [
            (await SignInNewUserAsync()).AccessToken,
            (await SignInAsAsync(Roles.InventoryManager)).AccessToken
        ];
        foreach (var token in tokens)
        {
            AssertError(await GetAsync(Coupons, token), HttpStatusCode.Forbidden, "forbidden");
            AssertError(
                await SendToAsync(HttpMethod.Post, Coupons, token, Fixed(NewCode())),
                HttpStatusCode.Forbidden,
                "forbidden");
            AssertError(
                await SendToAsync(HttpMethod.Patch, $"{Coupons}/{id}/status", token, new { isActive = false }),
                HttpStatusCode.Forbidden,
                "forbidden");
            AssertError(
                await SendToAsync(HttpMethod.Delete, $"{Coupons}/{id}", token), HttpStatusCode.Forbidden, "forbidden");
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync(Coupons, accessToken: null)).Status);
    }

    // The tests share one database, so every code is new.
    private static string NewCode() => $"C{Guid.NewGuid():N}"[..20].ToUpperInvariant();

    private static object Fixed(string code, Guid[]? productIds = null, Guid[]? categoryIds = null) =>
        new { code, discountType = "FixedAmount", discountValue = 50, productIds, categoryIds };

    private static IEnumerable<Guid> Ids(JsonElement coupon, string list) =>
        coupon.GetProperty(list).EnumerateArray().Select(Id);

    private Task<AuthResult> CreateAsync(object coupon) => SendToAsync(HttpMethod.Post, Coupons, Token, coupon);

    private Task<AuthResult> UpdateAsync(Guid id, object coupon) =>
        SendToAsync(HttpMethod.Put, $"{Coupons}/{id}", Token, coupon);

    private Task<AuthResult> SetStatusAsync(Guid id, object status) =>
        SendToAsync(HttpMethod.Patch, $"{Coupons}/{id}/status", Token, status);

    private Task<AuthResult> DeleteAsync(string path) => SendToAsync(HttpMethod.Delete, path, Token);

    private async Task<List<Guid>> ListIdsAsync(string query) =>
        [.. (await GetAsync($"{Coupons}?{query}", Token)).Data.GetProperty("items").EnumerateArray().Select(Id)];

    private async Task<Guid> AddCategoryAsync()
    {
        var added = await SendToAsync(HttpMethod.Post, "/api/v1/admin/categories", Token, new { name = NewCode() });
        Assert.Equal(HttpStatusCode.Created, added.Status);
        return Id(added.Data);
    }

    private Task SetUsedCountAsync(Guid id, int count) => WithDatabaseAsync(db => db.Coupons
        .Where(coupon => coupon.Id == id)
        .ExecuteUpdateAsync(set => set.SetProperty(coupon => coupon.UsedCount, count), Cancellation));

    private async Task<List<string>> GetAuditedActionsAsync(Guid id)
    {
        List<string> actions = [];
        await WithDatabaseAsync(async db => actions = await db.AuditLogs
            .Where(entry => entry.EntityName == "Coupon" && entry.EntityId == $"{id}")
            .OrderBy(entry => entry.Id)
            .Select(entry => entry.Action)
            .ToListAsync(Cancellation));
        return actions;
    }
}
