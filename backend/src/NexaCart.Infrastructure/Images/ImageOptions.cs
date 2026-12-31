using System.ComponentModel.DataAnnotations;

namespace NexaCart.Infrastructure.Images;

public sealed class ImageOptions
{
    public const string SectionName = "Images";

    /// <summary>The folder that holds the uploaded images. It must survive a new release.</summary>
    [Required]
    public string Directory { get; init; } = "";

    /// <summary>The address that serves the folder, without a slash at the end.</summary>
    [Required, RegularExpression(@"^(/|https?://).*[^/]\z")]
    public string BaseUrl { get; init; } = "/uploads";
}
