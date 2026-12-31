using System.Net;
using NexaCart.Application.Users;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public sealed class BrandTests(ApiFactory factory) : AuthTestBase(factory), IAsyncLifetime
{
    private const string Path = "/api/v1/admin/brands";

    private string _token = "";

    public async ValueTask InitializeAsync() => _token = (await SignInAsAsync(Roles.ProductManager)).AccessToken;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Brand_can_be_added_changed_and_deleted()
    {
        var name = NewName();
        var created = await CreateAsync(new { name });
        Assert.Equal(HttpStatusCode.Created, created.Status);
        Assert.Equal(name.ToLowerInvariant(), created.Data.GetProperty("slug").GetString());
        var id = Id(created);

        var updated = await SendToAsync(
            HttpMethod.Put, $"{Path}/{id}", _token, new { name, nameAr = "سامسونج", description = "Phones" });
        Assert.Equal("سامسونج", updated.Data.GetProperty("nameAr").GetString());
        Assert.Equal(updated.Data.GetRawText(), (await GetAsync($"{Path}/{id}", _token)).Data.GetRawText());

        Assert.Equal(
            HttpStatusCode.NoContent, (await SendToAsync(HttpMethod.Delete, $"{Path}/{id}", _token)).Status);
        AssertError(await GetAsync($"{Path}/{id}", _token), HttpStatusCode.NotFound, "brand_not_found");
    }

    [Fact]
    public async Task Name_and_slug_are_unique()
    {
        var name = NewName();
        await CreateAsync(new { name });

        AssertError(
            await CreateAsync(new { name = $" {name.ToUpperInvariant()}" }),
            HttpStatusCode.Conflict,
            "brand_name_taken");
        AssertError(
            await CreateAsync(new { name = NewName(), slug = name.ToLowerInvariant() }),
            HttpStatusCode.Conflict,
            "slug_taken");
    }

    [Fact]
    public async Task Same_brand_added_at_the_same_moment_is_saved_once()
    {
        var brand = new { name = NewName() };

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => CreateAsync(brand)));

        Assert.Single(results, result => result.Status == HttpStatusCode.Created);
        Assert.Equal(7, results.Count(result => result.Status == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Store_shows_only_active_brands()
    {
        var shown = Id(await CreateAsync(new { name = NewName() }));
        var hidden = Id(await CreateAsync(new { name = NewName(), isActive = false }));

        var store = (await GetAsync("/api/v1/brands", accessToken: null)).Data.EnumerateArray()
            .Select(brand => brand.GetProperty("id").GetInt32()).ToList();

        Assert.Contains(shown, store);
        Assert.DoesNotContain(hidden, store);
    }

    [Fact]
    public async Task Customers_can_not_manage_brands()
    {
        var customer = (await SignInNewUserAsync()).AccessToken;

        AssertError(
            await SendToAsync(HttpMethod.Post, Path, customer, new { name = NewName() }),
            HttpStatusCode.Forbidden,
            "forbidden");
    }

    private static string NewName() => $"B{Guid.NewGuid():N}";

    private Task<AuthResult> CreateAsync(object brand) => SendToAsync(HttpMethod.Post, Path, _token, brand);

    private static int Id(AuthResult result) => result.Data.GetProperty("id").GetInt32();
}
