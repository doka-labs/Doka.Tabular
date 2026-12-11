namespace Doka.Tabular;

/// <summary>A stored file as reported by the storage adapter.</summary>
[PublicAPI]
public sealed class TabularStoredFile
{
    /// <summary>Creates the result of a storage.</summary>
    /// <param name="exportId">The export of the request.</param>
    /// <param name="fileId">The identifier assigned by the storage.</param>
    /// <param name="byteSize">The stored size.</param>
    /// <param name="sha256">The hash of the stored bytes.</param>
    public TabularStoredFile(
        Guid exportId,
        Guid fileId,
        long byteSize,
        Sha256Hash sha256
    )
    {
        ArgumentNullException.ThrowIfNull(sha256);
        ExportId = exportId;
        FileId = fileId;
        ByteSize = byteSize;
        Sha256 = sha256;
    }

    /// <summary>Gets the export.</summary>
    public Guid ExportId { get; }

    /// <summary>Gets the stored file.</summary>
    public Guid FileId { get; }

    /// <summary>Gets the stored size.</summary>
    public long ByteSize { get; }

    /// <summary>Gets the hash of the stored bytes.</summary>
    public Sha256Hash Sha256 { get; }
}
