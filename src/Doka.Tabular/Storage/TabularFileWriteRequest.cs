namespace Doka.Tabular;

/// <summary>A file to store.</summary>
[PublicAPI]
public sealed class TabularFileWriteRequest
{
    internal TabularFileWriteRequest(
        Guid exportId,
        string fileName,
        string contentType,
        long byteSize,
        Sha256Hash sha256
    )
    {
        ExportId = exportId;
        FileName = fileName;
        ContentType = contentType;
        ByteSize = byteSize;
        Sha256 = sha256;
    }

    /// <summary>Gets the export the file belongs to.</summary>
    public Guid ExportId { get; }

    /// <summary>Gets the display file name.</summary>
    public string FileName { get; }

    /// <summary>Gets the MIME type, without charset.</summary>
    public string ContentType { get; }

    /// <summary>Gets the size of the final bytes.</summary>
    public long ByteSize { get; }

    /// <summary>Gets the hash of the final bytes.</summary>
    public Sha256Hash Sha256 { get; }
}
