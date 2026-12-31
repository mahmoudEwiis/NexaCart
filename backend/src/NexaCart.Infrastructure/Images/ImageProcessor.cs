using NexaCart.Application.Images;
using SkiaSharp;

namespace NexaCart.Infrastructure.Images;

/// <summary>
/// Turns an uploaded file into images that are safe to publish. They are drawn again from the pixels, so nothing else in
/// the file, such as a script or the place where a photo was taken, is kept.
/// </summary>
internal static class ImageProcessor
{
    private const int Quality = 82;

    private static readonly SKSamplingOptions Smooth = new(SKFilterMode.Linear, SKMipmapMode.Linear);

    /// <summary>Returns the large and the small WebP image, or throws when the file isn't a usable image.</summary>
    public static (byte[] Large, byte[] Small) Process(byte[] file)
    {
        using var data = SKData.CreateCopy(file);
        // Looks at the content. The name and type the client sent say nothing.
        using var codec = SKCodec.Create(data) ?? throw ImageErrors.UnsupportedType();
        if (codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp))
        {
            throw ImageErrors.UnsupportedType();
        }

        // Known from the header, before any memory is used for the pixels.
        if ((long)codec.Info.Width * codec.Info.Height > ImageRules.MaxMegapixels * 1_000_000L)
        {
            throw ImageErrors.TooManyPixels();
        }

        var size = FindSize(codec);
        using var srgb = SKColorSpace.CreateSrgb();
        using var bitmap = new SKBitmap(new SKImageInfo(
            size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Premul, srgb));
        if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success)
        {
            throw ImageErrors.Damaged();
        }

        bitmap.SetImmutable();
        using var image = SKImage.FromBitmap(bitmap);
        return (
            Draw(image, codec.EncodedOrigin, ImageRules.LargeSize),
            Draw(image, codec.EncodedOrigin, ImageRules.SmallSize));
    }

    /// <summary>
    /// The smallest size that the decoder can give and that is still large enough. The photo of a phone then needs a few
    /// megabytes instead of fifty. A PNG only comes in full.
    /// </summary>
    private static SKSizeI FindSize(SKCodec codec)
    {
        for (var eighths = 1; eighths < 8; eighths++)
        {
            var size = codec.GetScaledDimensions(eighths / 8f);
            if (Math.Max(size.Width, size.Height) >= ImageRules.LargeSize)
            {
                return size;
            }
        }

        return codec.Info.Size;
    }

    /// <summary>Makes it fit in a square of this size. Smaller images keep their size.</summary>
    private static byte[] Draw(SKImage image, SKEncodedOrigin origin, int size)
    {
        // From LeftTop on, the camera was held sideways.
        var (width, height) = origin >= SKEncodedOrigin.LeftTop
            ? (image.Height, image.Width)
            : (image.Width, image.Height);
        var scale = Math.Min(1f, size / (float)Math.Max(width, height));

        using var srgb = SKColorSpace.CreateSrgb();
        using var surface = SKSurface.Create(new SKImageInfo(
            Math.Max(1, (int)MathF.Round(width * scale)),
            Math.Max(1, (int)MathF.Round(height * scale)),
            SKColorType.Rgba8888,
            SKAlphaType.Premul,
            srgb));
        surface.Canvas.Clear(SKColors.Transparent);
        surface.Canvas.Scale(scale);
        surface.Canvas.Concat(ToUpright(origin, width, height));
        surface.Canvas.DrawImage(image, 0, 0, Smooth);

        using var result = surface.Snapshot();
        using var encoded = result.Encode(SKEncodedImageFormat.Webp, Quality);
        return encoded.ToArray();
    }

    /// <summary>Turns the stored pixels the way the camera was held.</summary>
    private static SKMatrix ToUpright(SKEncodedOrigin origin, int width, int height) => origin switch
    {
        SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, width, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, width, 0, -1, height, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, height, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new SKMatrix(0, -1, width, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, width, -1, 0, height, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, height, 0, 0, 1),
        _ => SKMatrix.Identity
    };
}
