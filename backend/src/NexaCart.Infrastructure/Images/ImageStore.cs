using Microsoft.Extensions.Logging;
using NexaCart.Application.Images;

namespace NexaCart.Infrastructure.Images;

/// <summary>Checks and stores uploaded images, and removes them again.</summary>
internal sealed partial class ImageStore(IFileStorage storage, ILogger<ImageStore> logger) : IDisposable
{
    // One image can take 100 MB of memory while it is processed.
    private readonly SemaphoreSlim _processing = new(2);

    public string BaseUrl => storage.BaseUrl;

    /// <summary>
    /// Stores the image under a new key, runs the action that saves the key, and removes the image when that fails.
    /// </summary>
    public async Task AddAsync(
        string folder, ImageUpload upload, Func<string, Task> save, CancellationToken cancellationToken)
    {
        var (large, small) = await ProcessAsync(upload, cancellationToken);
        // Never reused, so browsers can keep an image forever.
        var key = $"{folder}/{Guid.NewGuid():N}";
        try
        {
            await storage.SaveAsync(ImageFiles.Large(key), large, cancellationToken);
            await storage.SaveAsync(ImageFiles.Small(key), small, cancellationToken);
            await save(key);
        }
        catch
        {
            await RemoveAsync(key);
            throw;
        }
    }

    /// <summary>
    /// Call it after the change is saved. A file that can't be removed is only logged, because nothing uses it any more.
    /// </summary>
    public async Task RemoveAsync(params IEnumerable<string?> keys)
    {
        foreach (var key in keys.OfType<string>())
        {
            try
            {
                await storage.DeleteAsync(ImageFiles.Large(key));
                await storage.DeleteAsync(ImageFiles.Small(key));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                LogNotRemoved(logger, key, exception);
            }
        }
    }

    public void Dispose() => _processing.Dispose();

    private async Task<(byte[] Large, byte[] Small)> ProcessAsync(
        ImageUpload upload, CancellationToken cancellationToken)
    {
        if (upload.Length == 0)
        {
            throw ImageErrors.Missing();
        }

        if (upload.Length > ImageRules.MaxFileBytes)
        {
            throw ImageErrors.TooLarge();
        }

        await _processing.WaitAsync(cancellationToken);
        try
        {
            var file = new byte[upload.Length];
            await upload.Content.ReadExactlyAsync(file, cancellationToken);
            return ImageProcessor.Process(file);
        }
        finally
        {
            _processing.Release();
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The image {Key} could not be removed")]
    private static partial void LogNotRemoved(ILogger logger, string key, Exception exception);
}
