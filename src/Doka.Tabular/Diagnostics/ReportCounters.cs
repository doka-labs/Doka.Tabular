namespace Doka.Tabular;

internal readonly record struct ReportCounters(
    long RowsRead,
    long RowsImported,
    long RowsRejected,
    long RowsSkipped,
    long RowsPendingCommit,
    long RowsUncertain,
    long RowsWritten
);
