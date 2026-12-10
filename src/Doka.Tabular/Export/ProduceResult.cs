namespace Doka.Tabular;

/// <summary>Result of producing the document for a target.</summary>
internal sealed record ProduceResult(
    bool Success,
    bool Canceled,
    long RowsRead,
    long RowsWritten
);
