namespace Doka.Tabular;

/// <summary>Settings of a <see cref="TabularBatchDestination" />.</summary>
[PublicAPI]
public sealed record TabularBatchOptions
{
    /// <summary>
    /// Gets the number of records per batch, at least 1. In a partial import every batch is completed on its own,
    /// like an EF Core commit group; a smaller value is a configuration error of the call.
    /// </summary>
    public required int BatchSize { get; init; }

    /// <summary>
    /// Gets whether a strict multi-sheet import completes each sheet on its own instead of all sheets together; the
    /// default is <see langword="false" />. All write targets of a workbook use the same setting.
    /// </summary>
    public bool TransactionPerSheet { get; init; }
}
