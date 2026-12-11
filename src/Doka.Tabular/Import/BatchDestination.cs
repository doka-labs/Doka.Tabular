namespace Doka.Tabular;

/// <summary>Destination whose rows an application writer stores in batches.</summary>
internal sealed class BatchDestination<T> : TabularImportDestination<T>
{
    private readonly object _identity;
    private readonly TabularBatchOptions _options;
    private readonly ITabularBatchWriter<T>? _unit;
    private readonly Func<IReadOnlyList<T>, CancellationToken, Task<TabularBatchResult>> _write;

    /// <summary>Creates the destination.</summary>
    /// <param name="identity">The writer; sinks of the same writer in one call share its open rows.</param>
    /// <param name="write">Writes one batch.</param>
    /// <param name="unit">Completes and abandons; <see langword="null" /> when every batch is final.</param>
    /// <param name="options">The batch settings.</param>
    public BatchDestination(
        object identity,
        Func<IReadOnlyList<T>, CancellationToken, Task<TabularBatchResult>> write,
        ITabularBatchWriter<T>? unit,
        TabularBatchOptions options
    )
    {
        _identity = identity;
        _write = write;
        _unit = unit;
        _options = options;
    }

    internal override IImportSink<T> CreateSink(
        ImportCall call
    ) => new BatchSink<T>(BatchSession.Attach(call, _identity), _write, _unit, _options);
}
