using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using NexaCart.IntegrationTests.Infrastructure;

namespace NexaCart.IntegrationTests;

/// <summary>The web application, when this server also has its files.</summary>
[Collection(ApiTestGroup.Name)]
public sealed class WebFilesTests : IAsyncLifetime
{
    private readonly DirectoryInfo _files = Directory.CreateTempSubdirectory("nexacart-web-");
    private readonly WebApplicationFactory<Program> _app;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public WebFilesTests(ApiFactory factory)
    {
        File.WriteAllText(Path.Combine(_files.FullName, "index.html"), "<base href=\"/\">start page");
        File.WriteAllText(Path.Combine(_files.FullName, "main-ABCD1234.js"), new string('a', 5000));
        File.WriteAllText(Path.Combine(_files.FullName, "favicon.svg"), "<svg/>");
        _app = factory.WithWebHostBuilder(builder => builder.UseWebRoot(_files.FullName));
    }

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _files.Delete(recursive: true);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/products/linen-shirt")]
    [InlineData("/checkout/payment/5?success=true&source_data.pan=2346")]
    [InlineData("/index.html")]
    public async Task Every_page_starts_the_application(string path)
    {
        using var response = await GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("start page", await response.Content.ReadAsStringAsync(Cancellation), StringComparison.Ordinal);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("no-cache", response.Headers.CacheControl?.ToString());
        // The policy of the API doesn't allow the base address of the page.
        Assert.Equal("frame-ancestors 'none'", Assert.Single(response.Headers.GetValues("Content-Security-Policy")));
    }

    [Theory]
    [InlineData("/api/v1/nothing")]
    [InlineData("/uploads/nothing")]
    [InlineData("/main-OLD12345.js")]
    public async Task What_is_missing_is_not_a_page(string path)
    {
        using var response = await GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Files_are_compressed_and_kept_until_the_next_release()
    {
        using var script = await GetAsync("/main-ABCD1234.js", "br");
        Assert.Equal(["br"], script.Content.Headers.ContentEncoding);
        Assert.Equal(TimeSpan.FromDays(365), script.Headers.CacheControl?.MaxAge);

        using var icon = await GetAsync("/favicon.svg");
        Assert.Equal("no-cache", icon.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task Api_still_answers()
    {
        using var response = await GetAsync("/api/v1/status", "br");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(response.Content.Headers.ContentEncoding);
        Assert.Contains(
            "base-uri 'none'",
            Assert.Single(response.Headers.GetValues("Content-Security-Policy")),
            StringComparison.Ordinal);
    }

    private async Task<HttpResponseMessage> GetAsync(string path, string? encoding = null)
    {
        using var client = _app.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (encoding is not null)
        {
            request.Headers.Add("Accept-Encoding", encoding);
        }

        return await client.SendAsync(request, Cancellation);
    }
}
