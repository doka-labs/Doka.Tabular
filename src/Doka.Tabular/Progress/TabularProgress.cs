namespace Doka.Tabular;

/// <summary>
/// One progress report of an import or export, passed to the <see cref="IProgress{T}" /> of the call. A call reports at
/// every change of <see cref="Phase" /> or sheet, after every <see cref="RowInterval" /> records of a pass, after each
/// commit group or batch a write target completes, and exactly once with <see cref="TabularProgressPhase.Completed" />
/// at the end. The counters cover the whole call, all sheets of a workbook included.
/// </summary>
[PublicAPI]
public readonly struct TabularProgress
{
    /// <summary>The number of records of a pass between two reports of that pass.</summary>
    public const int RowInterval = 1000;

    internal TabularProgress(
        TabularProgressPhase phase,
        long rowsRead,
        long rowsRejected,
        long rowsWritten,
        long? bytesRead,
        long? totalBytes,
        TabularSheetName? sheetName
    )
    {
        Phase = phase;
        RowsRead = rowsRead;
        RowsRejected = rowsRejected;
        RowsWritten = rowsWritten;
        BytesRead = bytesRead;
        TotalBytes = totalBytes;
        SheetName = sheetName;
    }

    /// <summary>Gets the step of the call.</summary>
    public TabularProgressPhase Phase { get; }

    /// <summary>
    /// Gets the data records read so far: of an import from the input, counted once also when a table is read twice;
    /// of an export from the source.
    /// </summary>
    public long RowsRead { get; }

    /// <summary>
    /// Gets the records an import rejected so far, because of their own data errors or by the write target; 0 for an
    /// export.
    /// </summary>
    public long RowsRejected { get; }

    /// <summary>
    /// Gets the rows of an import that the write targets count as imported so far, or the rows an export wrote. An
    /// import without write target counts its released items only in the <see cref="TabularProgressPhase.Completed" />
    /// report. A later failure can take back rows counted before, so the final value can be lower.
    /// </summary>
    public long RowsWritten { get; }

    /// <summary>
    /// Gets the bytes a CSV import has read from its input in the current pass, including what the reader buffered
    /// ahead; a second pass starts again at 0. <see langword="null" /> for Excel, whose records are not stored in
    /// input order, for exports, and before the input is opened.
    /// </summary>
    public long? BytesRead { get; }

    /// <summary>
    /// Gets the length of the input of an import from its current position when it is known: for a seekable input or
    /// one the import buffered; <see langword="null" /> otherwise and for exports.
    /// </summary>
    public long? TotalBytes { get; }

    /// <summary>
    /// Gets the sheet a multi-sheet import or export is working on; <see langword="null" /> for single-table calls and
    /// in the <see cref="TabularProgressPhase.Completed" /> report.
    /// </summary>
    public TabularSheetName? SheetName { get; }
}
