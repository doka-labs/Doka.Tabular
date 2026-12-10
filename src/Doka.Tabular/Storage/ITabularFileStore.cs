namespace Doka.Tabular;

/// <summary>Storage adapter for exported files, for example a file service or a directory.</summary>
[PublicAPI]
public interface ITabularFileStore
{
    /// <summary>Stores a finished file. A returned result means the file is stored durably.</summary>
    /// <param name="request">Identity and metadata of the file.</param>
    /// <param name="content">Readable, seekable content at position 0; read during the call, neither kept nor closed.</param>
    /// <param name="cancellationToken">Cancels the storage.</param>
    /// <returns>The stored file.</returns>
    Task<TabularStoredFile> SaveAsync(
        TabularFileWriteRequest request,
        Stream content,
        CancellationToken cancellationToken
    );

    /// <summary>Deletes the file of an export; succeeds when the file is already gone.</summary>
    /// <param name="exportId">The export.</param>
    /// <param name="cancellationToken">Cancels the deletion.</param>
    /// <returns>A task that completes after deletion.</returns>
    Task DeleteAsync(
        Guid exportId,
        CancellationToken cancellationToken
    );
}
