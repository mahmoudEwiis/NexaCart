using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NexaCart.Application.Users;
using NexaCart.IntegrationTests.Infrastructure;
using SkiaSharp;

namespace NexaCart.IntegrationTests;

[Collection(ApiTestGroup.Name)]
public sealed class ImageTests(ApiFactory factory) : AuthTestBase(factory), IAsyncLifetime
{
    private const string Products = "/api/v1/admin/products";

    private string _token = "";

    public async ValueTask InitializeAsync() => _token = (await SignInAsAsync(Roles.ProductManager)).AccessToken;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData(SKEncodedImageFormat.Jpeg)]
    [InlineData(SKEncodedImageFormat.Png)]
    [InlineData(SKEncodedImageFormat.Webp)]
    public async Task Uploaded_image_is_stored_as_two_webp_files(SKEncodedImageFormat format)
    {
        var id = await CreateProductAsync();

        var added = await UploadAsync(id, TestImages.Create(2000, 1000, format));

        Assert.Equal(HttpStatusCode.OK, added.Status);
        var image = Assert.Single(added.Data.EnumerateArray());
        Assert.True(image.GetProperty("isPrimary").GetBoolean());
        await AssertSizeAsync(Url(image), 1600, 800);
        await AssertSizeAsync(SmallUrl(image), 400, 200);
    }

    [Fact]
    public async Task Small_image_is_not_enlarged()
    {
        var image = Assert.Single(
            (await UploadAsync(await CreateProductAsync(), TestImages.Create(120, 60))).Data.EnumerateArray());

        await AssertSizeAsync(Url(image), 120, 60);
        await AssertSizeAsync(SmallUrl(image), 120, 60);
    }

    [Fact]
    public async Task Phone_photo_is_turned_upright_and_loses_its_hidden_data()
    {
        var photo = TestImages.AddSidewaysExif(TestImages.Create(200, 100, SKEncodedImageFormat.Jpeg));

        var added = await UploadAsync(await CreateProductAsync(), photo);

        var file = await DownloadAsync(Url(added.Data[0]));
        using var stored = TestImages.Decode(file);
        Assert.Equal((100, 200), (stored.Width, stored.Height));
        // The red left side is on top after a quarter turn clockwise.
        Assert.True(stored.GetPixel(50, 20).Red > 200);
        Assert.True(stored.GetPixel(50, 180).Blue > 200);
        Assert.DoesNotContain("EXIF", Encoding.Latin1.GetString(file), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Files_that_are_not_usable_images_are_rejected()
    {
        var id = await CreateProductAsync();
        var png = TestImages.Create(300, 300);

        // The name and type say PNG in every case.
        await AssertRejectedAsync(id, "<svg xmlns='http://www.w3.org/2000/svg'><script/></svg>"u8.ToArray(), "image_type");
        await AssertRejectedAsync(id, "GIF89a\u0001\0\u0001\0\0\0\0;"u8.ToArray(), "image_type");
        await AssertRejectedAsync(id, png[..(png.Length / 2)], "image_damaged");
        await AssertRejectedAsync(id, HugePng(), "image_dimensions");
        await AssertRejectedAsync(id, [], "not_empty");
        await AssertRejectedAsync(id, new byte[(10 * 1024 * 1024) + 1], "image_too_large");
        await AssertRejectedAsync(id, new byte[11 * 1024 * 1024], "image_too_large");

        using var empty = new MultipartFormDataContent { { new StringContent("x"), "other" } };
        AssertField(await SendFormAsync(HttpMethod.Post, $"{Products}/{id}/images", empty), "not_empty");
    }

    [Fact]
    public async Task Images_can_be_arranged_and_always_have_one_primary()
    {
        var id = await CreateProductAsync();
        await UploadAsync(id);
        await UploadAsync(id);
        var images = (await UploadAsync(id)).Data;
        var (first, second, third) = (Id(images[0]), Id(images[1]), Id(images[2]));
        Assert.Equal(first, Primary(images));

        var primary = await SendToAsync(HttpMethod.Put, $"{Products}/{id}/images/{third}/primary", _token);
        Assert.Equal(third, Primary(primary.Data));
        Assert.Equal([first, second, third], Ids(primary.Data));

        var ordered = await OrderAsync(id, second, third, first);
        Assert.Equal([second, third, first], Ids(ordered.Data));

        // The product shows the same images, and the list shows the primary one.
        var product = await GetAsync($"{Products}/{id}", _token);
        Assert.Equal(ordered.Data.GetRawText(), product.Data.GetProperty("images").GetRawText());
        var name = product.Data.GetProperty("name").GetString();
        var listed = (await GetAsync($"{Products}?search={name}", _token)).Data.GetProperty("items")[0];
        Assert.Equal(Url(ordered.Data[1]), listed.GetProperty("image").GetProperty("url").GetString());

        var left = await SendToAsync(HttpMethod.Delete, $"{Products}/{id}/images/{third}", _token);
        Assert.Equal([second, first], Ids(left.Data));
        Assert.Equal(second, Primary(left.Data));
        await AssertGoneAsync(Url(ordered.Data[1]));
        await AssertGoneAsync(SmallUrl(ordered.Data[1]));

        AssertError(await OrderAsync(id, second, third, first), HttpStatusCode.Conflict, "images_changed");
        AssertError(await OrderAsync(id, second, second), HttpStatusCode.Conflict, "images_changed");
        AssertError(
            await SendToAsync(HttpMethod.Put, $"{Products}/{id}/images/{third}/primary", _token),
            HttpStatusCode.NotFound,
            "image_not_found");
    }

    [Fact]
    public async Task Uploads_at_the_same_moment_keep_the_limit_and_one_primary()
    {
        var id = await CreateProductAsync();

        var results = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => UploadAsync(id)));

        Assert.Equal(10, results.Count(result => result.Status == HttpStatusCode.OK));
        Assert.All(
            results.Where(result => result.Status != HttpStatusCode.OK),
            result => AssertError(result, HttpStatusCode.UnprocessableEntity, "too_many_images"));
        var images = (await GetAsync($"{Products}/{id}", _token)).Data.GetProperty("images");
        Assert.Equal(10, images.GetArrayLength());
        Primary(images);
    }

    [Fact]
    public async Task Uploading_does_not_block_saving_the_open_form()
    {
        var created = await SendToAsync(HttpMethod.Post, Products, _token, NewProduct());
        var id = Id(created.Data);
        await UploadAsync(id);

        var saved = await SendToAsync(HttpMethod.Put, $"{Products}/{id}", _token, new
        {
            name = "Saved",
            version = created.Data.GetProperty("version").GetString(),
            variants = new[] { new { sku = NewName(), price = 5 } }
        });

        Assert.Equal(HttpStatusCode.OK, saved.Status);
        Assert.Single(saved.Data.GetProperty("images").EnumerateArray());
    }

    [Fact]
    public async Task Images_of_a_deleted_product_are_removed()
    {
        var id = await CreateProductAsync();
        var image = (await UploadAsync(id)).Data[0];

        await SendToAsync(HttpMethod.Delete, $"{Products}/{id}", _token);

        await AssertGoneAsync(Url(image));
        AssertError(await UploadAsync(id), HttpStatusCode.NotFound, "product_not_found");
        await WithDatabaseAsync(async db =>
            Assert.False(await db.ProductImages.AnyAsync(entry => entry.ProductId == id, Cancellation)));
    }

    [Theory]
    [InlineData("categories", "image")]
    [InlineData("brands", "logo")]
    public async Task Category_image_and_brand_logo_can_be_replaced_and_removed(string kind, string field)
    {
        var path = $"/api/v1/admin/{kind}";
        var id = Id((await SendToAsync(HttpMethod.Post, path, _token, new { name = NewName() })).Data);

        var first = await UploadToAsync(HttpMethod.Put, $"{path}/{id}/{field}", TestImages.Create(10, 10));
        var oldUrl = first.Data.GetProperty(field).GetProperty("url").GetString()!;
        await AssertSizeAsync(oldUrl, 10, 10);

        var second = await UploadToAsync(HttpMethod.Put, $"{path}/{id}/{field}", TestImages.Create(20, 20));
        var url = second.Data.GetProperty(field).GetProperty("url").GetString()!;
        await AssertSizeAsync(url, 20, 20);
        await AssertGoneAsync(oldUrl);

        var shown = (await GetAsync($"/api/v1/{kind}", accessToken: null)).Data.EnumerateArray()
            .Single(item => Id(item) == id);
        Assert.Equal(url, shown.GetProperty(field).GetProperty("url").GetString());

        // Saving the other fields keeps the image.
        var renamed = await SendToAsync(HttpMethod.Put, $"{path}/{id}", _token, new { name = NewName() });
        Assert.Equal(url, renamed.Data.GetProperty(field).GetProperty("url").GetString());

        var removed = await SendToAsync(HttpMethod.Delete, $"{path}/{id}/{field}", _token);
        Assert.Equal(JsonValueKind.Null, removed.Data.GetProperty(field).ValueKind);
        await AssertGoneAsync(url);

        var last = await UploadToAsync(HttpMethod.Put, $"{path}/{id}/{field}", TestImages.Create(10, 10));
        await SendToAsync(HttpMethod.Delete, $"{path}/{id}", _token);
        await AssertGoneAsync(last.Data.GetProperty(field).GetProperty("url").GetString()!);
    }

    [Fact]
    public async Task Only_product_staff_can_upload()
    {
        var path = $"{Products}/{await CreateProductAsync()}/images";
        _token = (await SignInAsAsync(Roles.InventoryManager)).AccessToken;

        AssertError(
            await UploadToAsync(HttpMethod.Post, path, TestImages.Create(10, 10)),
            HttpStatusCode.Forbidden,
            "forbidden");
    }

    // The tests share one database, so every name and SKU is new.
    private static string NewName() => $"I{Guid.NewGuid():N}".ToUpperInvariant();

    private static object NewProduct() =>
        new { name = NewName(), variants = new[] { new { sku = NewName(), price = 5 } } };

    private async Task<Guid> CreateProductAsync() =>
        Id((await SendToAsync(HttpMethod.Post, Products, _token, NewProduct())).Data);

    private Task<AuthResult> UploadAsync(Guid productId, byte[]? file = null) =>
        UploadToAsync(HttpMethod.Post, $"{Products}/{productId}/images", file ?? TestImages.Create(10, 10));

    private Task<AuthResult> UploadToAsync(HttpMethod method, string path, byte[] file)
    {
        var content = new ByteArrayContent(file);
        content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        return SendFormAsync(method, path, new MultipartFormDataContent { { content, "file", "../photo.png" } });
    }

    private Task<AuthResult> SendFormAsync(HttpMethod method, string path, MultipartFormDataContent form) =>
        SendAsync(
            new HttpRequestMessage(method, path)
            {
                Content = form,
                Headers = { Authorization = new AuthenticationHeaderValue("Bearer", _token) }
            },
            Factory);

    private Task<AuthResult> OrderAsync(Guid productId, params Guid[] imageIds) =>
        SendToAsync(HttpMethod.Put, $"{Products}/{productId}/images/order", _token, new { imageIds });

    private async Task AssertRejectedAsync(Guid productId, byte[] file, string code) =>
        AssertField(await UploadAsync(productId, file), code);

    private static void AssertField(AuthResult result, string code)
    {
        AssertError(result, HttpStatusCode.BadRequest, "validation_failed");
        var error = Assert.Single(result.Body.GetProperty("errors").EnumerateArray());
        Assert.Equal("file", error.GetProperty("field").GetString());
        Assert.Equal(code, error.GetProperty("code").GetString());
    }

    private async Task<byte[]> DownloadAsync(string url)
    {
        using var client = CreateClient(Factory);
        using var response = await client.GetAsync(new Uri(url, UriKind.Relative), Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/webp", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("immutable", response.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        return await response.Content.ReadAsByteArrayAsync(Cancellation);
    }

    private async Task AssertSizeAsync(string url, int width, int height)
    {
        using var image = TestImages.Decode(await DownloadAsync(url));
        Assert.Equal((width, height), (image.Width, image.Height));
    }

    private async Task AssertGoneAsync(string url)
    {
        using var client = CreateClient(Factory);
        using var response = await client.GetAsync(new Uri(url, UriKind.Relative), Cancellation);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    /// <summary>A small file whose header promises 30,000 by 30,000 pixels.</summary>
    private static byte[] HugePng()
    {
        var png = TestImages.Create(10, 10);
        BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(16), 30_000);
        BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(20), 30_000);
        BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(29), Crc(png.AsSpan(12, 17)));
        return png;
    }

    private static uint Crc(ReadOnlySpan<byte> bytes)
    {
        var crc = uint.MaxValue;
        foreach (var value in bytes)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) == 1 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
            }
        }

        return ~crc;
    }

    private static Guid Id(JsonElement element) => element.GetProperty("id").GetGuid();

    private static IEnumerable<Guid> Ids(JsonElement images) => images.EnumerateArray().Select(Id);

    private static Guid Primary(JsonElement images) =>
        Id(Assert.Single(images.EnumerateArray(), image => image.GetProperty("isPrimary").GetBoolean()));

    private static string Url(JsonElement image) => image.GetProperty("image").GetProperty("url").GetString()!;

    private static string SmallUrl(JsonElement image) =>
        image.GetProperty("image").GetProperty("smallUrl").GetString()!;
}
