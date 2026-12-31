using FluentValidation;
using FluentValidation.Results;

namespace NexaCart.Application.Images;

/// <summary>Reported like any other invalid field, because the image is a field of the form.</summary>
public static class ImageErrors
{
    /// <summary>The name of the form field.</summary>
    public const string Field = "file";

    public static ValidationException Missing() => Create("not_empty", "Choose an image.");

    public static ValidationException TooLarge() =>
        Create("image_too_large", $"The image can be up to {ImageRules.MaxFileMegabytes} MB.");

    public static ValidationException UnsupportedType() =>
        Create("image_type", "Use a JPEG, PNG or WebP image.");

    public static ValidationException TooManyPixels() =>
        Create("image_dimensions", $"The image can have up to {ImageRules.MaxMegapixels} megapixels.");

    public static ValidationException Damaged() => Create("image_damaged", "The image is damaged. Choose another one.");

    private static ValidationException Create(string code, string message) =>
        new([new ValidationFailure(Field, message) { ErrorCode = code }]);
}
