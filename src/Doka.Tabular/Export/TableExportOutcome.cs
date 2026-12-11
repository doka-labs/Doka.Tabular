namespace Doka.Tabular;

internal sealed record TableExportOutcome(
    bool Success,
    bool Canceled,
    long RowsRead,
    long RowsWritten
);
