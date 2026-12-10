namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Content of the completion function of a journaled import; it carries no context, stream, or records.</summary>
[PublicAPI]
public sealed class TabularImportCompleted
{
    internal TabularImportCompleted(
        Guid operationId,
        Guid journalEntryId,
        JournalScope scope,
        ImportJournalDecision decision,
        ImportReportData report
    )
    {
        OperationId = operationId;
        JournalEntryId = journalEntryId;
        Scope = scope;
        Decision = decision;
        Status = report.Status;
        IsComplete = report.IsComplete;
        TotalErrorCount = report.TotalErrorCount;
        OmittedErrorCount = report.OmittedErrorCount;
        RowsRead = report.RowsRead;
        RowsImported = report.RowsImported;
        RowsRejected = report.RowsRejected;
        RowsSkipped = report.RowsSkipped;
        RowsUncertain = report.RowsUncertain;
    }

    /// <summary>Gets the operation identifier of the call.</summary>
    public Guid OperationId { get; }

    /// <summary>Gets the log entry of the call.</summary>
    public Guid JournalEntryId { get; }

    /// <summary>Gets the scope.</summary>
    public JournalScope Scope { get; }

    /// <summary>Gets the journal decision.</summary>
    public ImportJournalDecision Decision { get; }

    /// <summary>Gets the report status.</summary>
    public ReportStatus Status { get; }

    /// <summary>Gets whether all selected rows were checked.</summary>
    public bool IsComplete { get; }

    /// <summary>Gets the number of all errors.</summary>
    public long TotalErrorCount { get; }

    /// <summary>Gets the number of omitted error details.</summary>
    public long OmittedErrorCount { get; }

    /// <summary>Gets the delimited records.</summary>
    public long RowsRead { get; }

    /// <summary>Gets the committed rows.</summary>
    public long RowsImported { get; }

    /// <summary>Gets the rejected rows.</summary>
    public long RowsRejected { get; }

    /// <summary>Gets the skipped existing records.</summary>
    public long RowsSkipped { get; }

    /// <summary>Gets the rows with uncertain storage.</summary>
    public long RowsUncertain { get; }
}
