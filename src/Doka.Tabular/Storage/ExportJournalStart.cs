namespace Doka.Tabular;

internal sealed record ExportJournalStart(
    Guid OperationId,
    string FileName,
    string Format,
    TimeSpan? Retention,
    TimeProvider Time
);
