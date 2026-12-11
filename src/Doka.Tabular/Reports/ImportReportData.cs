namespace Doka.Tabular;

internal sealed record ImportReportData(
    ReportStatus Status,
    bool IsComplete,
    long RowsRead,
    long RowsImported,
    long RowsRejected,
    long RowsSkipped,
    long RowsPendingCommit,
    long RowsUncertain,
    IReadOnlyList<TabularError> Errors,
    long TotalErrorCount,
    long OmittedErrorCount,
    TabularError? FatalError,
    TabularReportDiagnostics Diagnostics,
    ImportJournalResult? Journal
)
{
    public IReadOnlyList<TabularRejectedRecord> RejectedRecordLocations { get; init; } = [];

    public char? CsvDelimiter { get; init; }
}
