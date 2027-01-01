using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Net.Http.Headers;

namespace NexaCart.API.Common;

/// <summary>
/// Serves the web application from this server, when its files are in wwwroot. On a hosting with one site for everything,
/// nothing else can. The containers have a web server of their own instead.
/// </summary>
public static partial class WebFiles
{
    private const string StartPage = "index.html";
    private const string Brotli = "br";
    private const string CompressedExtension = "." + Brotli;
    private static readonly string[] OtherPaths = ["/api", "/uploads", "/swagger", "/health"];

    /// <summary>Only for files that everybody can see. Compressing answers with secrets in them could reveal those.</summary>
    public static IServiceCollection AddWebFiles(this IServiceCollection services) =>
        services.AddResponseCompression(options =>
        {
            options.EnableForHttps = true;
            options.MimeTypes = ["text/javascript", "application/javascript", "text/css", "image/svg+xml"];
            options.Providers.Add<BrotliCompressionProvider>();
            options.Providers.Add<GzipCompressionProvider>();
        });

    public static void UseWebFiles(this WebApplication app)
    {
        var startPage = app.Environment.WebRootFileProvider.GetFileInfo(StartPage);
        if (!startPage.Exists)
        {
            return;
        }

        app.UseResponseCompression();
        app.Use((context, next) =>
        {
            // Packing the store already compressed these files, and better than there is time for here.
            var compressed = context.Request.Path + CompressedExtension;
            if (AcceptsBrotli(context.Request) && app.Environment.WebRootFileProvider.GetFileInfo(compressed).Exists)
            {
                context.Request.Path = compressed;
            }

            return next(context);
        });
        app.UseStaticFiles(new StaticFileOptions
        {
            ContentTypeProvider = new ContentTypes(),
            OnPrepareResponse = context =>
            {
                var response = context.Context.Response;
                if (context.File.Name.EndsWith(CompressedExtension, StringComparison.Ordinal))
                {
                    response.Headers.ContentEncoding = Brotli;
                    response.Headers.Append(HeaderNames.Vary, HeaderNames.AcceptEncoding);
                }

                // Files with a hash in their name never change. Browsers ask again for the others.
                SetHeaders(
                    response,
                    HashedName().IsMatch(WithoutCompression(context.File.Name))
                        ? "public, max-age=31536000, immutable"
                        : "no-cache");
            }
        });
        app.Use(async (context, next) =>
        {
            if (!IsPage(context))
            {
                await next(context);
                return;
            }

            // Every other address is a page of the application. It shows itself when there is no such page.
            context.Response.ContentType = "text/html; charset=utf-8";
            SetHeaders(context.Response, "no-cache");
            if (HttpMethods.IsHead(context.Request.Method))
            {
                context.Response.ContentLength = startPage.Length;
                return;
            }

            await context.Response.SendFileAsync(startPage, context.RequestAborted);
        });
    }

    private static bool AcceptsBrotli(HttpRequest request) =>
        (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
        && request.GetTypedHeaders().AcceptEncoding.Any(encoding =>
            encoding.Value.Equals(Brotli, StringComparison.OrdinalIgnoreCase) && encoding.Quality is not 0);

    private static string WithoutCompression(string path) =>
        path.EndsWith(CompressedExtension, StringComparison.Ordinal) ? path[..^CompressedExtension.Length] : path;

    private static bool IsPage(HttpContext context)
    {
        var path = context.Request.Path;
        return context.GetEndpoint() is null
            && (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method))
            && !Path.HasExtension(path)
            && !OtherPaths.Any(other => path.StartsWithSegments(other, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The rest of the policy is in the page itself, where this part has no effect.</summary>
    private static void SetHeaders(HttpResponse response, string cacheControl)
    {
        response.Headers.CacheControl = cacheControl;
        response.Headers.ContentSecurityPolicy = "frame-ancestors 'none'";
        response.Headers["Permissions-Policy"] = "camera=(), geolocation=(), microphone=()";
    }

    [GeneratedRegex(@"-[A-Z0-9]{8}\.[a-z0-9]+$")]
    private static partial Regex HashedName();

    /// <summary>A compressed script is still a script.</summary>
    private sealed class ContentTypes : IContentTypeProvider
    {
        private readonly FileExtensionContentTypeProvider _known = new();

        public bool TryGetContentType(string subpath, [MaybeNullWhen(false)] out string contentType) =>
            _known.TryGetContentType(WithoutCompression(subpath), out contentType);
    }
}
