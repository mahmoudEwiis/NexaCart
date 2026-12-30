using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NexaCart.Infrastructure.Persistence;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public sealed class AuthTests(ApiFactory factory)
{
    private const string Password = "Passw0rd1";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Register_creates_a_customer_with_a_normalized_phone_number()
    {
        var email = NewEmail();

        var result = await RegisterAsync(email);

        Assert.Equal(HttpStatusCode.Created, result.Status);
        Assert.Equal(email, result.Data.GetProperty("email").GetString());
        Assert.Equal("+201012345678", result.Data.GetProperty("phoneNumber").GetString());
        Assert.Equal(["Customer"], result.Data.GetProperty("roles").EnumerateArray().Select(role => role.GetString()));
        Assert.DoesNotContain("password", result.Body.GetRawText(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Register_ignores_a_role_sent_by_the_client()
    {
        var result = await PostAsync("register", new
        {
            fullName = "Sara Ali",
            email = NewEmail(),
            phoneNumber = "01012345678",
            password = Password,
            role = "SuperAdmin"
        });

        Assert.Equal(HttpStatusCode.Created, result.Status);
        Assert.Equal(["Customer"], result.Data.GetProperty("roles").EnumerateArray().Select(role => role.GetString()));
    }

    [Theory]
    [InlineData("fullName", " ", "not_empty")]
    [InlineData("email", "not-an-email", "email")]
    [InlineData("phoneNumber", "0221234567", "phone_number")]
    [InlineData("phoneNumber", "01012345678\n", "phone_number")]
    [InlineData("password", "Sh0rt", "minimum_length")]
    [InlineData("password", "onlyletters", "password_too_simple")]
    [InlineData("password", "1234567890", "password_too_simple")]
    [InlineData("password", null, "not_empty")]
    public async Task Register_rejects_an_invalid_field(string field, string? value, string code)
    {
        var request = new Dictionary<string, string?>
        {
            ["fullName"] = "Sara Ali",
            ["email"] = NewEmail(),
            ["phoneNumber"] = "01012345678",
            ["password"] = Password,
            [field] = value
        };

        var result = await PostAsync("register", request);

        Assert.Equal(HttpStatusCode.BadRequest, result.Status);
        var error = Assert.Single(result.Body.GetProperty("errors").EnumerateArray());
        Assert.Equal(field, error.GetProperty("field").GetString());
        Assert.Equal(code, error.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Register_rejects_an_email_that_differs_only_in_case()
    {
        var email = NewEmail();
        await RegisterAsync(email);

        AssertError(await RegisterAsync(email.ToUpperInvariant()), HttpStatusCode.Conflict, "email_taken");
    }

    [Fact]
    public async Task Register_at_the_same_moment_creates_one_account()
    {
        var email = NewEmail();

        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => RegisterAsync(email)));

        Assert.Single(results, result => result.Status == HttpStatusCode.Created);
        Assert.All(
            results.Where(result => result.Status != HttpStatusCode.Created),
            result => AssertError(result, HttpStatusCode.Conflict, "email_taken"));
    }

    [Fact]
    public async Task Login_gives_a_working_access_token_and_a_protected_cookie()
    {
        var email = NewEmail();
        await RegisterAsync(email);

        var login = await LoginAsync(email);

        Assert.Equal(HttpStatusCode.OK, login.Status);
        Assert.Contains("httponly", login.SetCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", login.SetCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", login.SetCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/v1/auth", login.SetCookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(login.RefreshToken, login.Body.GetRawText(), StringComparison.Ordinal);

        var me = await GetMeAsync(login.AccessToken);
        Assert.Equal(HttpStatusCode.OK, me.Status);
        Assert.Equal(email, me.Data.GetProperty("email").GetString());
    }

    [Fact]
    public async Task Login_gives_the_same_answer_for_a_wrong_password_and_an_unknown_email()
    {
        var email = NewEmail();
        await RegisterAsync(email);

        var wrongPassword = await LoginAsync(email, "Wrong-passw0rd");
        var unknownEmail = await LoginAsync(NewEmail());

        AssertError(wrongPassword, HttpStatusCode.Unauthorized, "invalid_credentials");
        AssertError(unknownEmail, HttpStatusCode.Unauthorized, "invalid_credentials");
        Assert.Equal(Message(wrongPassword), Message(unknownEmail));
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_even_for_the_right_one()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await LoginAsync(email, "Wrong-passw0rd");
        }

        AssertError(await LoginAsync(email), HttpStatusCode.Unauthorized, "invalid_credentials");

        await WithDatabaseAsync(db => db.Users
            .Where(user => user.Email == email)
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.LockoutEnd, DateTimeOffset.UtcNow), Cancellation));
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(email)).Status);
    }

    [Fact]
    public async Task Disabled_account_cannot_sign_in_refresh_or_read_its_profile()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        var login = await LoginAsync(email);
        await WithDatabaseAsync(db => db.Users
            .Where(user => user.Email == email)
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.IsActive, false), Cancellation));

        AssertError(await LoginAsync(email), HttpStatusCode.Forbidden, "account_disabled");
        AssertError(await LoginAsync(email, "Wrong-passw0rd"), HttpStatusCode.Unauthorized, "invalid_credentials");
        AssertError(await GetMeAsync(login.AccessToken), HttpStatusCode.Unauthorized, "session_ended");
        AssertError(await RefreshAsync(login.RefreshToken), HttpStatusCode.Unauthorized, "session_ended");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-token")]
    public async Task Me_needs_a_valid_access_token(string? token) =>
        AssertError(await GetMeAsync(token), HttpStatusCode.Unauthorized, "unauthorized");

    [Fact]
    public async Task Me_rejects_a_token_signed_with_another_key()
    {
        await using var other = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("Jwt:Key", "another-signing-key-that-the-api-does-not-know"));
        var email = NewEmail();
        await RegisterAsync(email);
        var foreign = await LoginAsync(email, Password, other);

        Assert.Equal(HttpStatusCode.OK, foreign.Status);
        AssertError(await GetMeAsync(foreign.AccessToken), HttpStatusCode.Unauthorized, "unauthorized");
    }

    [Fact]
    public async Task Refresh_replaces_the_token()
    {
        var login = await SignInNewUserAsync();

        var refreshed = await RefreshAsync(login.RefreshToken);

        Assert.Equal(HttpStatusCode.OK, refreshed.Status);
        Assert.NotEqual(login.RefreshToken, refreshed.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, (await GetMeAsync(refreshed.AccessToken)).Status);
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(refreshed.RefreshToken)).Status);
    }

    [Fact]
    public async Task Refresh_from_several_tabs_at_once_keeps_the_session()
    {
        var login = await SignInNewUserAsync();

        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => RefreshAsync(login.RefreshToken)));

        var winner = Assert.Single(results, result => result.Status == HttpStatusCode.OK);
        Assert.All(
            results.Where(result => result != winner),
            result => AssertError(result, HttpStatusCode.Conflict, "refresh_in_progress"));
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(winner.RefreshToken)).Status);
    }

    [Fact]
    public async Task Reusing_an_old_token_ends_the_session()
    {
        var login = await SignInNewUserAsync();
        var refreshed = await RefreshAsync(login.RefreshToken);
        var userId = UserId(login);
        await WithDatabaseAsync(db => db.UserSessions
            .Where(session => session.UserId == userId)
            .ExecuteUpdateAsync(set => set
                .SetProperty(session => session.LastUsedAt, DateTimeOffset.UtcNow.AddMinutes(-1)), Cancellation));

        AssertError(await RefreshAsync(login.RefreshToken), HttpStatusCode.Unauthorized, "session_ended");
        AssertError(await RefreshAsync(refreshed.RefreshToken), HttpStatusCode.Unauthorized, "session_ended");
    }

    [Fact]
    public async Task Expired_session_cannot_be_refreshed()
    {
        var login = await SignInNewUserAsync();
        var userId = UserId(login);
        await WithDatabaseAsync(db => db.UserSessions
            .Where(session => session.UserId == userId)
            .ExecuteUpdateAsync(set => set
                .SetProperty(session => session.ExpiresAt, DateTimeOffset.UtcNow.AddSeconds(-1)), Cancellation));

        AssertError(await RefreshAsync(login.RefreshToken), HttpStatusCode.Unauthorized, "session_ended");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-token")]
    public async Task Refresh_needs_a_valid_cookie(string? token) =>
        AssertError(await RefreshAsync(token), HttpStatusCode.Unauthorized, "session_ended");

    [Fact]
    public async Task Logout_ends_this_device_only_and_deletes_the_cookie()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        var phone = await LoginAsync(email);
        var laptop = await LoginAsync(email);

        var logout = await PostAsync("logout", cookie: phone.RefreshToken);

        Assert.Equal(HttpStatusCode.NoContent, logout.Status);
        Assert.Contains("expires=Thu, 01 Jan 1970", logout.SetCookie, StringComparison.OrdinalIgnoreCase);
        AssertError(await RefreshAsync(phone.RefreshToken), HttpStatusCode.Unauthorized, "session_ended");
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(laptop.RefreshToken)).Status);
    }

    [Fact]
    public async Task Logout_works_without_a_session() =>
        Assert.Equal(HttpStatusCode.NoContent, (await PostAsync("logout")).Status);

    [Fact]
    public async Task Database_stores_only_the_hash_of_the_refresh_token()
    {
        var login = await SignInNewUserAsync();
        var userId = UserId(login);

        await WithDatabaseAsync(async db =>
        {
            var session = await db.UserSessions.SingleAsync(session => session.UserId == userId, Cancellation);
            Assert.Equal(64, session.TokenHash.Length);
            Assert.NotEqual(login.RefreshToken, session.TokenHash);
        });
    }

    [Fact]
    public async Task Too_many_logins_from_one_address_are_rejected()
    {
        await using var limited = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("RateLimiting:CredentialsPerMinute", "2"));
        using var client = CreateClient(limited);
        var request = new { email = NewEmail(), password = Password };

        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var allowed = await client.PostAsJsonAsync("/api/v1/auth/login", request, Cancellation);
            Assert.Equal(HttpStatusCode.Unauthorized, allowed.StatusCode);
        }

        using var rejected = await client.PostAsJsonAsync("/api/v1/auth/login", request, Cancellation);

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.NotNull(rejected.Headers.RetryAfter);
        var body = await rejected.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        Assert.Equal("too_many_requests", body.GetProperty("code").GetString());
    }

    private sealed record AuthResult(HttpStatusCode Status, JsonElement Body, string SetCookie)
    {
        public JsonElement Data => Body.GetProperty("data");

        public string AccessToken => Data.GetProperty("accessToken").GetString()!;

        public string RefreshToken => SetCookie.Split(';')[0].Split('=', 2)[1];
    }

    private static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    private static string? Message(AuthResult result) => result.Body.GetProperty("message").GetString();

    private static int UserId(AuthResult login) => login.Data.GetProperty("user").GetProperty("id").GetInt32();

    private static void AssertError(AuthResult result, HttpStatusCode status, string code)
    {
        Assert.Equal(status, result.Status);
        Assert.Equal(code, result.Body.GetProperty("code").GetString());
    }

    private Task<AuthResult> RegisterAsync(string email) => PostAsync(
        "register", new { fullName = "Sara Ali", email, phoneNumber = "01012345678", password = Password });

    private Task<AuthResult> LoginAsync(
        string email, string password = Password, WebApplicationFactory<Program>? app = null) =>
        PostAsync("login", new { email, password }, app: app);

    private async Task<AuthResult> SignInNewUserAsync()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        return await LoginAsync(email);
    }

    private Task<AuthResult> RefreshAsync(string? refreshToken) => PostAsync("refresh-token", cookie: refreshToken);

    private Task<AuthResult> GetMeAsync(string? accessToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/me");
        if (accessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        return SendAsync(request, factory);
    }

    private Task<AuthResult> PostAsync(
        string action, object? body = null, string? cookie = null, WebApplicationFactory<Program>? app = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/auth/{action}")
        {
            Content = body is null ? null : JsonContent.Create(body)
        };
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", $"refresh_token={cookie}");
        }

        return SendAsync(request, app ?? factory);
    }

    private static async Task<AuthResult> SendAsync(HttpRequestMessage request, WebApplicationFactory<Program> app)
    {
        using (request)
        {
            using var client = CreateClient(app);
            using var response = await client.SendAsync(request, Cancellation);
            var body = response.StatusCode == HttpStatusCode.NoContent
                ? default
                : await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
            var setCookie = response.Headers.TryGetValues("Set-Cookie", out var cookies) ? cookies.Single() : "";
            return new AuthResult(response.StatusCode, body, setCookie);
        }
    }

    // The tests send cookies themselves, to be able to send old ones.
    private static HttpClient CreateClient(WebApplicationFactory<Program> app) =>
        app.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    private async Task WithDatabaseAsync(Func<ApplicationDbContext, Task> action)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }
}
