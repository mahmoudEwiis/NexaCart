using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using NexaCart.Application.Images;
using NexaCart.Infrastructure.Images;

namespace NexaCart.API.Common;

public static class UploadedImages
{
    /// <summary>Opens the file a client sent, if there is one.</summary>
    public static ImageUpload ToImageUpload(this IFormFile? file) =>
        file is null ? throw ImageErrors.Missing() : new ImageUpload(file.OpenReadStream(), file.Length);

    /// <summary>Serves the uploaded images when they are kept in a folder of this server.</summary>
    public static void UseUploadedImages(this WebApplication app)
    {
        if (app.Services.GetRequiredService<IFileStorage>() is not LocalFileStorage storage
            || !storage.BaseUrl.StartsWith('/'))
        {
            return;
        }

        app.UseStaticFiles(new StaticFileOptions
        {
            RequestPath = storage.BaseUrl,
            FileProvider = new PhysicalFileProvider(storage.RootPath),
            // Anything else that ends up in the folder is not served.
            ContentTypeProvider = new FileExtensionContentTypeProvider(
                new Dictionary<string, string> { [".webp"] = "image/webp" }),
            OnPrepareResponse = context =>
            {
                context.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
                context.Context.Response.Headers.XContentTypeOptions = "nosniff";
            }
        });
    }
}
