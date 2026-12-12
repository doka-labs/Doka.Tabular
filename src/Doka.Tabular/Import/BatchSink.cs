namespace Doka.Tabular;

/// <summary>
/// Sink of one batch destination in one call. A unit of written rows ends with a completion or an abandonment of
/// the writer: after every batch in a partial import, once per table in a strict one, and once per workbook in a
/// strict workbook import without own scopes per sheet. Without a unit every batch is final.
/// </summary>
internal sealed partial class BatchSink<T, TBatch> : IImportSink<T>
{
    private readonly TabularBatchOptions _options;
    private readonly Func<ImportedRow<T>, TBatch> _project;
    private readonly BatchSession _session;
    private readonly ITabularBatchWriter<TBatch>? _unit;
    private readonly Func<IReadOnlyList<TBatch>, CancellationToken, Task<TabularBatchResult>> _write;

    /// <summary>The rows of this sink that stay whatever a later sheet does.</summary>
    private long _final;

    /// <summary>The rows of this sink counted as imported in a unit that a later sheet completes or abandons.</summary>
    private long _tentative;

    public BatchSink(
        BatchSession session,
        Func<ImportedRow<T>, TBatch> project,
        Func<IReadOnlyList<TBatch>, CancellationToken, Task<TabularBatchResult>> write,
        ITabularBatchWriter<TBatch>? unit,
        TabularBatchOptions options
    )
    {
        _session = session;
        _project = project;
        _write = write;
        _unit = unit;
        _options = options;
    }

    public bool RequiresInputHash => false;

    public object TransactionGroup => _session;

    public bool TransactionPerSheet => _options.TransactionPerSheet;

    public Task<SinkPreparation> PrepareAsync(
        ImportSinkStart start,
        CancellationToken cancellationToken
    )
    {
        var preparation = new SinkPreparation();
        if (_options.BatchSize < 1)
        {
            preparation.Errors.Add(TabularError.Configuration("BatchSize must be at least 1."));
        }

        return Task.FromResult(preparation);
    }

    // WHY: A batch destination has no import log and never requires the input hash, so the run asks no journal step.
    public Task<SinkPreparation> StartJournalAsync(
        CancellationToken cancellationToken
    ) => throw new UnreachableException("A batch destination has no import log.");

    // WHY: A batch destination has no import log and never requires the input hash, so the run asks no journal step.
    public Task<SinkPreparation> GateAsync(
        Sha256Hash hash,
        long byteSize,
        CancellationToken cancellationToken
    ) => throw new UnreachableException("A batch destination has no import log.");

    /// <summary>
    /// Abandons the open unit of an earlier sheet after a later sheet failed; rows of final batches stay imported,
    /// and rows of an unknown or unconfirmed outcome are uncertain.
    /// </summary>
    public async Task<SinkOutcome<T>> AbandonAsync()
    {
        var progress = new BatchProgress
        {
            Imported = _final,
            Open = _tentative,
        };

        if (_session.Uncertain)
        {
            if (progress.Open > 0)
            {
                progress.OpenUncertain();
            }
        }
        else
        {
            await AbandonOpenAsync(progress)
                .ConfigureAwait(false);
        }

        return progress.Outcome<T>();
    }

    public Task ReleaseAsync() => Task.CompletedTask;

    public Task<IReadOnlyList<TabularError>> FinishAsync(
        ImportReportData report
    ) => Task.FromResult<IReadOnlyList<TabularError>>([]);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
