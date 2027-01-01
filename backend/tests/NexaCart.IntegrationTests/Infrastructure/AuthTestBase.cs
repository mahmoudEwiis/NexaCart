using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NexaCart.Infrastructure.Persistence;

namespace NexaCart.IntegrationTests.Infrastructure;

/// <summary>Signs users in and calls the API as them.</summary>
public abstract class AuthTestBase(ApiFactory factory)
{
    protected const string Password = "Passw0rd1";

    protected static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    protected ApiFactory Factory { get; } = factory;

    protected sealed record AuthResult(HttpStatusCode Status, JsonElement Body, string SetCookie)
    {
        public JsonElement Data => Body.GetProperty("data");

        public string AccessToken => Data.GetProperty("accessToken").GetString()!;

        public string RefreshToken => SetCookie.Split(';')[0].Split('=', 2)[1];
    }

    protected static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    protected static string? Message(AuthResult result) => result.Body.GetProperty("message").GetString();

    /// <summary>An id that is random. Orders and what belongs to them still have numbers.</summary>
    protected static Guid GuidOf(JsonElement item) => item.GetProperty("id").GetGuid();

    protected static Guid UserId(AuthResult login) => login.Data.GetProperty("user").GetProperty("id").GetGuid();

    protected static void AssertError(AuthResult result, HttpStatusCode status, string code)
    {
        Assert.Equal(status, result.Status);
        Assert.Equal(code, result.Body.GetProperty("code").GetString());
    }

    protected Task<AuthResult> RegisterAsync(string email) => PostAsync(
        "register", new { fullName = "Sara Ali", email, phoneNumber = "01012345678", password = Password });

    protected Task<AuthResult> LoginAsync(
        string email, string password = Password, WebApplicationFactory<Program>? app = null) =>
        PostAsync("login", new { email, password }, app: app);

    protected async Task<AuthResult> SignInNewUserAsync()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        return await LoginAsync(email);
    }

    protected Task<AuthResult> RefreshAsync(string? refreshToken) => PostAsync("refresh-token", cookie: refreshToken);

    protected Task<AuthResult> GetMeAsync(string? accessToken) => SendAsync(HttpMethod.Get, "me", accessToken);

    protected Task<AuthResult> GetAsync(string path, string? accessToken) =>
        SendToAsync(HttpMethod.Get, path, accessToken);

    /// <summary>Signs in a new user who has these roles besides being a customer.</summary>
    protected async Task<AuthResult> SignInAsAsync(params string[] roles)
    {
        var email = NewEmail();
        await RegisterAsync(email);
        await WithDatabaseAsync(async db =>
        {
            var userId = await db.Users.Where(user => user.Email == email).Select(user => user.Id).SingleAsync(Cancellation);
            var roleIds = await db.Roles.Where(role => roles.Contains(role.Name)).Select(role => role.Id).ToListAsync(Cancellation);
            db.UserRoles.AddRange(roleIds.Select(roleId => new IdentityUserRole<Guid> { UserId = userId, RoleId = roleId }));
            await db.SaveChangesAsync(Cancellation);
        });
        return await LoginAsync(email);
    }

    protected Task<AuthResult> SendAsync(
        HttpMethod method, string action, string? accessToken, object? body = null) =>
        SendToAsync(method, $"/api/v1/auth/{action}", accessToken, body);

    protected Task<AuthResult> SendToAsync(HttpMethod method, string path, string? accessToken, object? body = null)
    {
        var request = new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : JsonContent.Create(body)
        };
        if (accessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        return SendAsync(request, Factory);
    }

    protected Task<AuthResult> PostAsync(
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

        return SendAsync(request, app ?? Factory);
    }

    protected static async Task<AuthResult> SendAsync(HttpRequestMessage request, WebApplicationFactory<Program> app)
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
    protected static HttpClient CreateClient(WebApplicationFactory<Program> app) =>
        app.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    protected async Task WithDatabaseAsync(Func<ApplicationDbContext, Task> action)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }
}
