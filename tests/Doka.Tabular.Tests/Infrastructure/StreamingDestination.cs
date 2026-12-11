namespace Doka.Tabular.Tests.Infrastructure;

/// <summary>
/// A write target that takes the rows one at a time and records its work in a log the test shares with the map: each
/// written row, and how reading ended for each table. It can end a table early with a fatal error, like a failed
/// commit, after a number of rows.
/// </summary>
/// <typeparam name="T">The record type.</typeparam>
internal sealed class StreamingDestination<T> : TabularImportDestination<T>
{
    private readonly Func<T, string> _describe;
    private readonly List<string> _log;

    public StreamingDestination(
        List<string> log,
        Func<T, string> describe
    )
    {
        _log = log;
        _describe = describe;
    }

    /// <summary>Gets the number of rows after which a table ends with a fatal error; <see langword="null" /> never.</summary>
    public int? FailAfter { get; init; }

    /// <summary>Gets whether the target uses its own transaction scope per sheet.</summary>
    public bool PerSheet { get; init; }

    /// <summary>Gets the transaction group of the target; its sheets share it.</summary>
    private object Group { get; } = new();

    public List<T> Written { get; } = [];

    /// <summary>Gets, per written table, whether reading failed and whether it was canceled.</summary>
    public List<(bool ReadFailed, bool Canceled)> Ends { get; } = [];

    internal override IImportSink<T> CreateSink(
        ImportCall call
    ) => new Sink(this);

    private sealed class Sink : IImportSink<T>
    {
        private readonly StreamingDestination<T> _owner;

        public Sink(
            StreamingDestination<T> owner
        )
        {
            _owner = owner;
        }

        public bool RequiresInputHash => false;

        public object TransactionGroup => _owner.Group;

        public bool TransactionPerSheet => _owner.PerSheet;

        public Task<SinkPreparation> PrepareAsync(
            ImportSinkStart start,
            CancellationToken cancellationToken
        ) => Task.FromResult(new SinkPreparation());

        public Task<SinkPreparation> StartJournalAsync(
            CancellationToken cancellationToken
        ) => Task.FromResult(new SinkPreparation());

        public Task<SinkPreparation> GateAsync(
            Sha256Hash hash,
            long byteSize,
            CancellationToken cancellationToken
        ) => Task.FromResult(new SinkPreparation());

        public async Task<SinkOutcome<T>> WriteAsync(
            IImportRowFeed<T> rows,
            ImportSinkWrite write,
            CancellationToken cancellationToken
        )
        {
            List<T> items = [];
            TabularError? fatal = null;
            while (await rows.MoveNextAsync())
            {
                if (items.Count == _owner.FailAfter)
                {
                    fatal = TabularError.Create(
                        TabularErrorCodes.Persistence.CommitUnknown,
                        TabularErrorKind.Technical,
                        "The target ended the table.");

                    break;
                }

                var item = rows.Current.Item;
                _owner._log.Add($"write {_owner._describe(item)}");
                items.Add(item);
            }

            _owner.Written.AddRange(items);
            _owner.Ends.Add((rows.ReadFailed, rows.Canceled));

            return new SinkOutcome<T>
            {
                RowsImported = items.Count,
                Items = items,
                Fatal = fatal,
                Canceled = rows.Canceled,
                CommitConfirmed = fatal is null,
            };
        }

        public Task<SinkOutcome<T>> AbandonAsync() => Task.FromResult(new SinkOutcome<T>());

        public Task ReleaseAsync() => Task.CompletedTask;

        public Task<IReadOnlyList<TabularError>> FinishAsync(
            ImportReportData report
        ) => Task.FromResult<IReadOnlyList<TabularError>>([]);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
