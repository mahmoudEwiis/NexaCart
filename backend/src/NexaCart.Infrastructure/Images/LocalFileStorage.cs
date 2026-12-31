using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace NexaCart.Infrastructure.Images;

/// <summary>Keeps the files in a folder that the API serves itself.</summary>
public sealed class LocalFileStorage : IFileStorage
{
    public LocalFileStorage(IOptions<ImageOptions> options, IHostEnvironment environment)
    {
        BaseUrl = options.Value.BaseUrl;
        RootPath = Path.GetFullPath(Path.Combine(environment.ContentRootPath, options.Value.Directory));
        Directory.CreateDirectory(RootPath);
    }

    public string BaseUrl { get; }

    public string RootPath { get; }

    public async Task SaveAsync(string name, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
    {
        var path = Path.Combine(RootPath, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllBytesAsync(path, content, cancellationToken);
    }

    public Task DeleteAsync(string name)
    {
        var path = Path.Combine(RootPath, name);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }
}
