using SkiaSharp;

namespace NexaCart.IntegrationTests.Infrastructure;

/// <summary>Draws the images that the tests upload.</summary>
public static class TestImages
{
    /// <summary>The left half is red and the right half is blue.</summary>
    public static byte[] Create(int width, int height, SKEncodedImageFormat format = SKEncodedImageFormat.Png)
    {
        using var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        using var blue = new SKPaint { Color = SKColors.Blue };
        canvas.Clear(SKColors.Red);
        canvas.DrawRect(width / 2f, 0, width / 2f, height, blue);
        return bitmap.Encode(format, 95).ToArray();
    }

    /// <summary>Adds what a phone writes when it is held upright: turn the image a quarter clockwise.</summary>
    public static byte[] AddSidewaysExif(byte[] jpeg)
    {
        byte[] exif =
        [
            0xFF, 0xE1, 0x00, 0x22, // The segment and its length.
            (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0, 0,
            (byte)'M', (byte)'M', 0, 42, 0, 0, 0, 8,
            0, 1, // One entry: orientation, one short, 6.
            0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, 6, 0, 0,
            0, 0, 0, 0
        ];
        return [.. jpeg[..2], .. exif, .. jpeg[2..]];
    }

    public static SKBitmap Decode(byte[] file) => SKBitmap.Decode(file);
}
