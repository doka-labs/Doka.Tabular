namespace Doka.Tabular.Samples.Journals;

/// <summary>A storage adapter in a directory; it uses the export id as file id, so deletion can find the file.</summary>
public sealed class DirectoryFileStore : ITabularFileStore
{
    private readonly string _directory;

    public DirectoryFileStore(
        string directory
    )
    {
        _directory = directory;
    }

    public async Task<TabularStoredFile> SaveAsync(
        TabularFileWriteRequest request,
        Stream content,
        CancellationToken cancellationToken
    )
    {
        await using var target = File.Create(PathFor(request.ExportId));
        await content.CopyToAsync(target, cancellationToken);

        return new TabularStoredFile(request.ExportId, request.ExportId, request.ByteSize, request.Sha256);
    }

    public Task DeleteAsync(
        Guid exportId,
        CancellationToken cancellationToken
    )
    {
        // File.Delete succeeds for a missing file, which the contract requires.
        File.Delete(PathFor(exportId));

        return Task.CompletedTask;
    }

    /// <summary>Opens a stored file for a download; the caller disposes the stream.</summary>
    public Stream OpenRead(
        Guid fileId
    ) => File.OpenRead(PathFor(fileId));

    private string PathFor(
        Guid id
    ) => Path.Combine(_directory, id.ToString("N"));
}
