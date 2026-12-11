namespace Doka.Tabular.Benchmarks;

/// <summary>A file store in memory, so a measurement of the file target contains no disk access of the store.</summary>
public sealed class MemoryStore : ITabularFileStore
{
    public Dictionary<Guid, byte[]> Files { get; } = [];

    public async Task<TabularStoredFile> SaveAsync(
        TabularFileWriteRequest request,
        Stream content,
        CancellationToken cancellationToken
    )
    {
        using var copy = new MemoryStream();
        await content.CopyToAsync(copy, cancellationToken);
        Files[request.ExportId] = copy.ToArray();

        return new TabularStoredFile(request.ExportId, request.ExportId, request.ByteSize, request.Sha256);
    }

    public Task DeleteAsync(
        Guid exportId,
        CancellationToken cancellationToken
    )
    {
        Files.Remove(exportId);

        return Task.CompletedTask;
    }
}
