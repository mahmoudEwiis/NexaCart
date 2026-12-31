using System.Net;
using System.Text.Json;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public sealed class ProfileTests(ApiFactory factory) : AuthTestBase(factory)
{
    [Fact]
    public async Task Profile_can_be_changed()
    {
        var login = await SignInNewUserAsync();

        var saved = await SendAsync(HttpMethod.Put, "me", login.AccessToken,
            new { fullName = " Mona Ahmed ", phoneNumber = "01112345678", language = "ar" });

        Assert.Equal(HttpStatusCode.OK, saved.Status);
        var me = (await GetMeAsync(login.AccessToken)).Data;
        Assert.Equal("Mona Ahmed", me.GetProperty("fullName").GetString());
        Assert.Equal("+201112345678", me.GetProperty("phoneNumber").GetString());
        Assert.Equal("ar", me.GetProperty("language").GetString());
        Assert.Equal(me.GetRawText(), saved.Data.GetRawText());
    }

    [Fact]
    public async Task Other_fields_in_the_request_are_ignored()
    {
        var login = await SignInNewUserAsync();
        var before = login.Data.GetProperty("user");

        var saved = await SendAsync(HttpMethod.Put, "me", login.AccessToken, new
        {
            fullName = "Sara Ali",
            phoneNumber = "01012345678",
            language = "en",
            email = NewEmail(),
            emailConfirmed = true,
            isActive = false
        });

        Assert.Equal(HttpStatusCode.OK, saved.Status);
        Assert.Equal(before.GetRawText(), saved.Data.GetRawText());
    }

    [Fact]
    public async Task Invalid_values_are_rejected_per_field()
    {
        var login = await SignInNewUserAsync();

        var rejected = await SendAsync(HttpMethod.Put, "me", login.AccessToken,
            new { fullName = " ", phoneNumber = "0221234567", language = "fr" });

        AssertError(rejected, HttpStatusCode.BadRequest, "validation_failed");
        var codes = rejected.Body.GetProperty("errors").EnumerateArray()
            .ToDictionary(Read("field"), Read("code"));
        Assert.Equal("not_empty", codes["fullName"]);
        Assert.Equal("phone_number", codes["phoneNumber"]);
        Assert.Equal("unsupported_language", codes["language"]);
    }

    [Fact]
    public async Task Profile_needs_a_signed_in_user() =>
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await SendAsync(HttpMethod.Put, "me", accessToken: null, new { })).Status);

    private static Func<JsonElement, string> Read(string name) =>
        element => element.GetProperty(name).GetString()!;
}
