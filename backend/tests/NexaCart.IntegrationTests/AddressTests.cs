using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Shipping;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public sealed class AddressTests(ApiFactory factory) : AuthTestBase(factory)
{
    private const string Path = "/api/v1/addresses";

    [Fact]
    public async Task Governorates_are_public_and_have_both_names()
    {
        var result = await GetAsync("/api/v1/governorates", accessToken: null);

        Assert.Equal(HttpStatusCode.OK, result.Status);
        Assert.Equal(27, result.Data.GetArrayLength());
        Assert.Equal("Cairo", result.Data[0].GetProperty("nameEn").GetString());
        Assert.Equal("القاهرة", result.Data[0].GetProperty("nameAr").GetString());
    }

    [Fact]
    public async Task Saved_address_is_returned_with_its_governorate()
    {
        var token = (await SignInNewUserAsync()).AccessToken;

        var created = await CreateAsync(token, NewAddress(city: " Nasr City ", details: "  "));

        Assert.Equal(HttpStatusCode.Created, created.Status);
        Assert.Equal("Nasr City", created.Data.GetProperty("city").GetString());
        Assert.Equal("+201012345678", created.Data.GetProperty("phoneNumber").GetString());
        Assert.Equal("Cairo", created.Data.GetProperty("governorate").GetProperty("nameEn").GetString());
        Assert.Equal(JsonValueKind.Null, created.Data.GetProperty("additionalDetails").ValueKind);
        var read = await GetAsync($"{Path}/{Id(created)}", token);
        Assert.Equal(created.Data.GetRawText(), read.Data.GetRawText());
    }

    [Fact]
    public async Task First_address_is_the_default_and_there_is_always_exactly_one()
    {
        var token = (await SignInNewUserAsync()).AccessToken;
        var first = Id(await CreateAsync(token));
        var second = Id(await CreateAsync(token));
        var third = Id(await CreateAsync(token));
        Assert.Equal([(first, true), (third, false), (second, false)], await ListAsync(token));

        var changed = await SendToAsync(HttpMethod.Put, $"{Path}/{second}/default", token);
        Assert.Equal(HttpStatusCode.NoContent, changed.Status);
        Assert.Equal([(second, true), (third, false), (first, false)], await ListAsync(token));

        // The newest of the others takes over.
        await SendToAsync(HttpMethod.Delete, $"{Path}/{second}", token);
        Assert.Equal([(third, true), (first, false)], await ListAsync(token));

        await SendToAsync(HttpMethod.Delete, $"{Path}/{first}", token);
        Assert.Equal([(third, true)], await ListAsync(token));
    }

    [Fact]
    public async Task Update_replaces_the_fields_and_keeps_the_default()
    {
        var token = (await SignInNewUserAsync()).AccessToken;
        var id = Id(await CreateAsync(token, NewAddress(details: "Third floor")));

        var updated = await SendToAsync(
            HttpMethod.Put, $"{Path}/{id}", token, NewAddress(city: "Dokki", governorateId: 2));

        Assert.Equal(HttpStatusCode.OK, updated.Status);
        Assert.Equal("Dokki", updated.Data.GetProperty("city").GetString());
        Assert.Equal("Giza", updated.Data.GetProperty("governorate").GetProperty("nameEn").GetString());
        Assert.Equal(JsonValueKind.Null, updated.Data.GetProperty("additionalDetails").ValueKind);
        Assert.True(updated.Data.GetProperty("isDefault").GetBoolean());
    }

    [Fact]
    public async Task Addresses_of_another_user_look_like_missing_ones()
    {
        var owner = (await SignInNewUserAsync()).AccessToken;
        var id = Id(await CreateAsync(owner));
        var other = (await SignInNewUserAsync()).AccessToken;

        AuthResult[] attempts =
        [
            await GetAsync($"{Path}/{id}", other),
            await SendToAsync(HttpMethod.Put, $"{Path}/{id}", other, NewAddress(city: "Stolen")),
            await SendToAsync(HttpMethod.Put, $"{Path}/{id}/default", other),
            await SendToAsync(HttpMethod.Delete, $"{Path}/{id}", other)
        ];

        Assert.All(attempts, attempt => AssertError(attempt, HttpStatusCode.NotFound, "address_not_found"));
        Assert.Empty(await ListAsync(other));
        Assert.Equal("Nasr City", (await GetAsync($"{Path}/{id}", owner)).Data.GetProperty("city").GetString());
    }

    [Fact]
    public async Task Invalid_addresses_are_rejected()
    {
        var token = (await SignInNewUserAsync()).AccessToken;

        var empty = await CreateAsync(token, new { governorateId = 1 });
        AssertError(empty, HttpStatusCode.BadRequest, "validation_failed");
        var fields = empty.Body.GetProperty("errors").EnumerateArray()
            .Select(error => error.GetProperty("field").GetString()).Order();
        Assert.Equal(["buildingNumber", "city", "phoneNumber", "recipientName", "street"], fields);

        AssertError(
            await CreateAsync(token, NewAddress(governorateId: 99)),
            HttpStatusCode.UnprocessableEntity,
            "governorate_not_found");
        Assert.Empty(await ListAsync(token));
    }

    [Fact]
    public async Task Requests_at_the_same_moment_keep_the_limit_and_one_default()
    {
        var token = (await SignInNewUserAsync()).AccessToken;

        var results = await Task.WhenAll(
            Enumerable.Range(0, AddressRules.MaxPerUser + 5).Select(_ => CreateAsync(token)));

        Assert.Equal(AddressRules.MaxPerUser, results.Count(result => result.Status == HttpStatusCode.Created));
        Assert.All(
            results.Where(result => result.Status != HttpStatusCode.Created),
            result => AssertError(result, HttpStatusCode.UnprocessableEntity, "too_many_addresses"));

        var addresses = await ListAsync(token);
        await Task.WhenAll(addresses.Select(address =>
            SendToAsync(HttpMethod.Put, $"{Path}/{address.Id}/default", token)));

        Assert.Single(await ListAsync(token), address => address.IsDefault);
    }

    [Fact]
    public async Task Database_rejects_a_second_default()
    {
        var login = await SignInNewUserAsync();
        await CreateAsync(login.AccessToken);
        await CreateAsync(login.AccessToken);
        var userId = UserId(login);

        await WithDatabaseAsync(async db =>
        {
            var other = await db.Addresses.SingleAsync(
                address => address.UserId == userId && !address.IsDefault, Cancellation);
            other.IsDefault = true;

            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Cancellation));
            Assert.Contains("OneDefaultPerUser", error.InnerException!.Message, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task Addresses_need_a_signed_in_user() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync(Path, accessToken: null)).Status);

    private static object NewAddress(string city = "Nasr City", int governorateId = 1, string? details = null) => new
    {
        recipientName = "Sara Ali",
        phoneNumber = "01012345678",
        governorateId,
        city,
        street = "Abbas El Akkad",
        buildingNumber = "12",
        additionalDetails = details
    };

    private Task<AuthResult> CreateAsync(string token, object? address = null) =>
        SendToAsync(HttpMethod.Post, Path, token, address ?? NewAddress());

    private static int Id(AuthResult created) => created.Data.GetProperty("id").GetInt32();

    private async Task<List<(int Id, bool IsDefault)>> ListAsync(string token) =>
    [
        .. (await GetAsync(Path, token)).Data.EnumerateArray().Select(address =>
            (address.GetProperty("id").GetInt32(), address.GetProperty("isDefault").GetBoolean()))
    ];
}
