using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using NexaCart.API.Middleware;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public sealed class ApiFoundationTests(ApiFactory factory)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Success_uses_the_response_envelope()
    {
        var (status, body) = await SendAsync(HttpMethod.Get, "/api/v1/status");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.True(body.GetProperty("success").GetBoolean());
        Assert.Equal("The API is running", body.GetProperty("message").GetString());
        Assert.Equal("NexaCart API", body.GetProperty("data").GetProperty("name").GetString());
    }

    [Theory]
    [InlineData("/api/v1/status")]
    [InlineData("/api/v1/probe/crash")]
    [InlineData("/api/v1/nothing-here")]
    public async Task Every_answer_has_the_security_headers(string path)
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(path, Cancellation);

        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("DENY", Assert.Single(response.Headers.GetValues("X-Frame-Options")));
        Assert.Equal("strict-origin-when-cross-origin", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
        Assert.Contains(
            "frame-ancestors 'none'",
            Assert.Single(response.Headers.GetValues("Content-Security-Policy")),
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("unauthorized", HttpStatusCode.Unauthorized)]
    [InlineData("forbidden", HttpStatusCode.Forbidden)]
    [InlineData("not-found", HttpStatusCode.NotFound)]
    [InlineData("conflict", HttpStatusCode.Conflict)]
    [InlineData("invalid-state", HttpStatusCode.Conflict)]
    [InlineData("business-rule", HttpStatusCode.UnprocessableEntity)]
    public async Task Expected_failures_map_to_their_status(string failure, HttpStatusCode expected)
    {
        var (status, body) = await SendAsync(HttpMethod.Get, $"/api/v1/probe/{failure}");

        Assert.Equal(expected, status);
        AssertError(body, "probe_code", "Probe message");
    }

    [Theory]
    [InlineData(true, StatusCodes.Status499ClientClosedRequest)]
    [InlineData(false, StatusCodes.Status500InternalServerError)]
    public async Task Failures_after_the_client_left_are_not_errors_of_the_server(bool left, int expected)
    {
        var handler = ActivatorUtilities.CreateInstance<GlobalExceptionHandler>(factory.Services);
        var context = new DefaultHttpContext
        {
            RequestServices = factory.Services,
            RequestAborted = new CancellationToken(canceled: left)
        };

        Assert.True(await handler.TryHandleAsync(context, new InvalidOperationException(), Cancellation));

        Assert.Equal(expected, context.Response.StatusCode);
    }

    [Theory]
    [InlineData("application/json")]
    [InlineData("text/plain")]
    public async Task Unexpected_failures_hide_their_details(string accept)
    {
        var (status, body) = await SendAsync(HttpMethod.Get, "/api/v1/probe/crash", accept: accept);

        Assert.Equal(HttpStatusCode.InternalServerError, status);
        AssertError(body, "unexpected_error", "An unexpected error occurred");
        Assert.DoesNotContain("secret", body.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Validation_reports_every_field_by_its_json_name()
    {
        var (status, body) = await SendAsync(
            HttpMethod.Post, "/api/v1/probe", """{ "fullName": "", "items": [{ "unitPrice": 0 }] }""");

        Assert.Equal(HttpStatusCode.BadRequest, status);
        AssertError(body, "validation_failed", "Validation failed");
        Assert.Equal(
            [("fullName", "not_empty"), ("items[0].unitPrice", "greater_than")],
            body.GetProperty("errors").EnumerateArray()
                .Select(e => (e.GetProperty("field").GetString()!, e.GetProperty("code").GetString()!)));
    }

    [Theory]
    [InlineData("""{ "items": [{ "unitPrice": "abc" }] }""")]
    [InlineData("{ not json")]
    [InlineData("")]
    public async Task Malformed_json_is_a_validation_error_without_type_names(string json)
    {
        var (status, body) = await SendAsync(HttpMethod.Post, "/api/v1/probe", json);

        Assert.Equal(HttpStatusCode.BadRequest, status);
        AssertError(body, "validation_failed", "Validation failed");
        Assert.NotEqual(0, body.GetProperty("errors").GetArrayLength());
        Assert.DoesNotContain("System.", body.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Valid_request_reaches_the_action()
    {
        var (status, body) = await SendAsync(HttpMethod.Post, "/api/v1/probe", """{ "fullName": "Mona" }""");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("Mona", body.GetProperty("data").GetString());
    }

    [Theory]
    [InlineData("GET", "/api/v1/missing", HttpStatusCode.NotFound)]
    [InlineData("GET", "/api/v9/status", HttpStatusCode.NotFound)]
    [InlineData("DELETE", "/api/v1/status", HttpStatusCode.MethodNotAllowed)]
    public async Task Routing_failures_use_the_error_shape(string method, string path, HttpStatusCode expected)
    {
        var (status, body) = await SendAsync(new HttpMethod(method), path);

        Assert.Equal(expected, status);
        AssertError(body);
    }

    [Fact]
    public async Task Swagger_describes_version_1()
    {
        var (status, body) = await SendAsync(HttpMethod.Get, "/swagger/v1/swagger.json");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.True(body.GetProperty("paths").TryGetProperty("/api/v1/status", out _));
    }

    [Fact]
    public async Task Swagger_is_off_in_production()
    {
        await using var production = factory.WithWebHostBuilder(
            builder => builder.UseEnvironment("Production").UseSetting("Payments:Provider", ""));
        using var client = production.CreateClient();

        using var response = await client.GetAsync(
            new Uri("/swagger/v1/swagger.json", UriKind.Relative), Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static void AssertError(JsonElement body, string? code = null, string? message = null)
    {
        Assert.False(body.GetProperty("success").GetBoolean());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("traceId").GetString()));
        Assert.Equal(JsonValueKind.Array, body.GetProperty("errors").ValueKind);

        var actualCode = body.GetProperty("code").GetString();
        var actualMessage = body.GetProperty("message").GetString();
        Assert.False(string.IsNullOrEmpty(actualCode));
        Assert.False(string.IsNullOrEmpty(actualMessage));
        Assert.Equal(code ?? actualCode, actualCode);
        Assert.Equal(message ?? actualMessage, actualMessage);
    }

    private async Task<(HttpStatusCode Status, JsonElement Body)> SendAsync(
        HttpMethod method, string path, string? json = null, string accept = "application/json")
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative));
        request.Headers.Add("Accept", accept);
        if (json is not null)
        {
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        }

        using var response = await client.SendAsync(request, Cancellation);
        return (response.StatusCode, await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation));
    }
}
