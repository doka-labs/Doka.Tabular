namespace Doka.Tabular;

internal sealed record ImportSinkStart(
    ImportStrategy Strategy,

    // WHY: WriteSession and ImportJournalRun in the EF package read this value; the inspection misses those reads.
    // ReSharper disable once NotAccessedPositionalProperty.Global
    bool IsWorkbook,
    Guid OperationId,

    // WHY: WriteSession and ImportJournalRun in the EF package read this value; the inspection misses those reads.
    // ReSharper disable once NotAccessedPositionalProperty.Global
    TimeProvider Time,
    bool IncludeItemLocations
);
