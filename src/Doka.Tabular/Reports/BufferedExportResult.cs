namespace Doka.Tabular;

/// <summary>Result of an export into the output buffer: the report and, only on complete success, the file.</summary>
[PublicAPI]
public sealed class BufferedExportResult
{
    internal BufferedExportResult(
        ExportReport report,
        Stream? file
    )
    {
        Report = report;
        File = file;
    }

    /// <summary>Gets the report.</summary>
    public ExportReport Report { get; }

    /// <summary>
    /// Gets the readable, seekable, read-only file at position 0 on complete success; otherwise <see langword="null" />.
    /// The caller owns and disposes the stream.
    /// </summary>
    public Stream? File { get; }

    /// <summary>Deconstructs into report and file.</summary>
    /// <param name="report">The report.</param>
    /// <param name="file">The file or <see langword="null" />.</param>
    public void Deconstruct(
        out ExportReport report,
        out Stream? file
    )
    {
        report = Report;
        file = File;
    }
}
