namespace Doka.Tabular;

/// <summary>Immutable result of an export.</summary>
[PublicAPI]
public sealed class ExportReport
{
    internal ExportReport(
        ExportReportData data
    )
    {
        Status = data.Status;
        IsComplete = data.IsComplete;
        RowsRead = data.RowsRead;
        RowsWritten = data.RowsWritten;
        Errors = data.Errors;
        TotalErrorCount = data.TotalErrorCount;
        OmittedErrorCount = data.OmittedErrorCount;
        FatalError = data.FatalError;
        PathOutput = data.PathOutput;
        StreamOutput = data.StreamOutput;
        FileId = data.FileId;
        Diagnostics = data.Diagnostics;
    }

    /// <summary>Gets the overall status.</summary>
    public ReportStatus Status { get; }

    /// <summary>Gets whether all sources were enumerated and the document was produced.</summary>
    public bool IsComplete { get; }

    /// <summary>Gets the enumerated source objects.</summary>
    public long RowsRead { get; }

    /// <summary>Gets the completely written data rows without header; no statement about publication.</summary>
    public long RowsWritten { get; }

    /// <summary>Gets the error details.</summary>
    public IReadOnlyList<TabularError> Errors { get; }

    /// <summary>Gets the number of all errors.</summary>
    public long TotalErrorCount { get; }

    /// <summary>Gets the number of errors omitted because of the detail limit.</summary>
    public long OmittedErrorCount { get; }

    /// <summary>Gets the error that ended the run.</summary>
    public TabularError? FatalError { get; }

    /// <summary>Gets the output state of a path export; <see langword="null" /> for other targets.</summary>
    public PathOutputState? PathOutput { get; }

    /// <summary>Gets the output state of a stream export; <see langword="null" /> for other targets.</summary>
    public StreamOutputState? StreamOutput { get; }

    /// <summary>Gets the stored file of a file-store export; set only after the file was stored.</summary>
    public Guid? FileId { get; }

    /// <summary>Gets correlation data.</summary>
    public TabularReportDiagnostics Diagnostics { get; }
}
