namespace NexaCart.Infrastructure.Images;

/// <summary>Keeps files that everyone may read. A cloud storage can replace the local folder.</summary>
public interface IFileStorage
{
    /// <summary>Put it, and a slash, before a file name to get the address of the file.</summary>
    string BaseUrl { get; }

    Task SaveAsync(string name, ReadOnlyMemory<byte> content, CancellationToken cancellationToken);

    /// <summary>Does nothing when the file doesn't exist.</summary>
    Task DeleteAsync(string name);
}
