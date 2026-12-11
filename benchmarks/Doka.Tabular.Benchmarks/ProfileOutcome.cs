namespace Doka.Tabular.Benchmarks;

/// <summary>What an import of a profile produced: status, rows, records in order, and invalid record numbers.</summary>
public sealed record ProfileOutcome(
    ReportStatus Status,
    long RowsRead,
    IReadOnlyList<object> Items,
    IReadOnlyList<long> ErrorRecords
);
