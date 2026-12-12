namespace Doka.Tabular;

/// <summary>Destination whose rows an application writer stores in batches.</summary>
/// <typeparam name="T">The record type of the map.</typeparam>
/// <typeparam name="TBatch">The element type the writer receives for each record.</typeparam>
internal sealed class BatchDestination<T, TBatch> : TabularImportDestination<T>
{
    private readonly object _identity;
    private readonly TabularBatchOptions _options;
    private readonly Func<ImportedRow<T>, TBatch> _project;
    private readonly ITabularBatchWriter<TBatch>? _unit;
    private readonly Func<IReadOnlyList<TBatch>, CancellationToken, Task<TabularBatchResult>> _write;

    /// <summary>Creates the destination.</summary>
    /// <param name="identity">The writer; sinks of the same writer in one call share its open rows.</param>
    /// <param name="project">Turns a read record into the element the writer receives.</param>
    /// <param name="write">Writes one batch.</param>
    /// <param name="unit">Completes and abandons; <see langword="null" /> when every batch is final.</param>
    /// <param name="options">The batch settings.</param>
    public BatchDestination(
        object identity,
        Func<ImportedRow<T>, TBatch> project,
        Func<IReadOnlyList<TBatch>, CancellationToken, Task<TabularBatchResult>> write,
        ITabularBatchWriter<TBatch>? unit,
        TabularBatchOptions options
    )
    {
        _identity = identity;
        _project = project;
        _write = write;
        _unit = unit;
        _options = options;
    }

    internal override IImportSink<T> CreateSink(
        ImportCall call
    ) => new BatchSink<T, TBatch>(BatchSession.Attach(call, _identity), _project, _write, _unit, _options);
}
