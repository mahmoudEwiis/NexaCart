namespace NexaCart.Application.Images;

/// <summary>A file as the client sent it. Nothing about it can be trusted.</summary>
public sealed record ImageUpload(Stream Content, long Length);

public static class ImageRules
{
    /// <summary>Enough for the photos of most phones.</summary>
    public const int MaxFileMegabytes = 10;

    public const long MaxFileBytes = MaxFileMegabytes * 1024 * 1024;

    /// <summary>A small file can unpack to a huge image that fills the server's memory.</summary>
    public const int MaxMegapixels = 25;

    /// <summary>The longest side of the stored image, in pixels.</summary>
    public const int LargeSize = 1600;

    /// <summary>The longest side of the small copy, for lists.</summary>
    public const int SmallSize = 400;

    public const int KeyMaxLength = 100;
}

/// <summary>The addresses of an image: one for its own page, and a small one for lists.</summary>
public sealed record ImageResponse(string Url, string SmallUrl)
{
    public static ImageResponse? From(string baseUrl, string? key) => key is null
        ? null
        : new ImageResponse($"{baseUrl}/{ImageFiles.Large(key)}", $"{baseUrl}/{ImageFiles.Small(key)}");
}

/// <summary>The names of the files stored for one key.</summary>
public static class ImageFiles
{
    public static string Large(string key) => $"{key}.webp";

    public static string Small(string key) => $"{key}-small.webp";
}
