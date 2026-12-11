namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Content of the completion function of a journaled export.</summary>
[PublicAPI]
public sealed class TabularExportCompleted
{
    internal TabularExportCompleted(
        Guid operationId,
        Guid exportId,
        JournalScope scope,
        ExportReport report,
        bool isReadyForDownload
    )
    {
        OperationId = operationId;
        JournalEntryId = exportId;
        ExportId = exportId;
        Scope = scope;
        Status = report.Status;
        IsComplete = report.IsComplete;
        TotalErrorCount = report.TotalErrorCount;
        OmittedErrorCount = report.OmittedErrorCount;
        FileId = report.FileId;
        IsReadyForDownload = isReadyForDownload;
    }

    /// <summary>Gets the operation identifier of the call.</summary>
    public Guid OperationId { get; }

    /// <summary>Gets the log entry of the call; equal to <see cref="ExportId" />.</summary>
    public Guid JournalEntryId { get; }

    /// <summary>Gets the export identifier.</summary>
    public Guid ExportId { get; }

    /// <summary>Gets the scope.</summary>
    public JournalScope Scope { get; }

    /// <summary>Gets the report status.</summary>
    public ReportStatus Status { get; }

    /// <summary>Gets whether all sources were enumerated and the document was produced.</summary>
    public bool IsComplete { get; }

    /// <summary>Gets the number of all errors.</summary>
    public long TotalErrorCount { get; }

    /// <summary>Gets the number of omitted error details.</summary>
    public long OmittedErrorCount { get; }

    /// <summary>Gets the file identifier of the store.</summary>
    public Guid? FileId { get; }

    /// <summary>Gets whether the stored file is ready for download.</summary>
    public bool IsReadyForDownload { get; }
}
