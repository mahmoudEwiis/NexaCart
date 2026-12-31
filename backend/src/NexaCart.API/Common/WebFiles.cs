using System.Text.RegularExpressions;
using Microsoft.AspNetCore.ResponseCompression;

namespace NexaCart.API.Common;

/// <summary>
/// Serves the web application from this server, when its files are in wwwroot. On a hosting with one site for everything,
/// nothing else can. The containers have a web server of their own instead.
/// </summary>
public static partial class WebFiles
{
    private const string StartPage = "index.html";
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
        app.UseStaticFiles(new StaticFileOptions
        {
            // Files with a hash in their name never change. Browsers ask again for the others.
            OnPrepareResponse = context => SetHeaders(
                context.Context.Response,
                HashedName().IsMatch(context.File.Name) ? "public, max-age=31536000, immutable" : "no-cache")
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
}
