namespace Doka.Tabular;

/// <summary>
/// Reports the progress of one call to the <see cref="IProgress{T}" /> of the application: at each phase or sheet
/// change, after every <see cref="TabularProgress.RowInterval" /> records of a pass, after each commit group or batch a
/// write target completes, and once at the end. The reporter exists only when the call set a progress, so a call
/// without one pays nothing beyond a null check per record.
/// </summary>
/// <remarks>
/// The callback is application code: an exception of it is the failure of the call with
/// <see cref="TabularErrorCodes.Callback.Failed" />, and the callback is not called again. A cancellation it throws
/// while the call is canceled belongs to the call. Reading reports throw the failure at once, so that the run ends like
/// after a technical abort; a write target reports after a commit or completion and must not end with an exception
/// there, so its failure is kept and thrown at the next record or taken by the run before its report.
/// </remarks>
internal sealed class ProgressReporter
{
    private readonly CancellationToken _cancellationToken;
    private readonly IProgress<TabularProgress> _progress;
    private readonly List<IReadCounts> _tables = [];
    private long? _bytesRead;
    private TabularError? _failure;
    private bool _failureTaken;
    private Stream? _input;
    private long _inputStart;
    private TabularProgressPhase _phase;
    private long _readDone;
    private long _readOpen;
    private long _rejectedDone;
    private long _rejectedOpen;
    private TabularSheetName? _sheetName;
    private int _steps;
    private long? _totalBytes;
    private long _writtenDone;
    private long _writtenOpen;

    /// <summary>Creates the reporter of one call.</summary>
    /// <param name="progress">The progress of the call.</param>
    /// <param name="cancellationToken">The token of the call, which tells its cancellation from a failure.</param>
    public ProgressReporter(
        IProgress<TabularProgress> progress,
        CancellationToken cancellationToken
    )
    {
        _progress = progress;
        _cancellationToken = cancellationToken;
    }

    /// <summary>Adds the read counters of a table of an import to every later report.</summary>
    public void Track(
        IReadCounts table
    ) => _tables.Add(table);

    /// <summary>
    /// Takes the input of an import for the byte counters: its length when it is seekable, and its read position when
    /// the records are read in input order. Must be followed by <see cref="Release" /> before the input is disposed.
    /// </summary>
    /// <param name="input">The prepared input the reader reads.</param>
    /// <param name="inOrder">Whether the read position tells how far the records are read.</param>
    public void Watch(
        Stream input,
        bool inOrder
    )
    {
        _inputStart = input.CanSeek
            ? input.Position
            : 0;

        _totalBytes = input.CanSeek
            ? input.Length - _inputStart
            : null;

        _input = inOrder
            ? input
            : null;

        _bytesRead = inOrder
            ? 0
            : null;
    }

    /// <summary>Keeps the last read position, because the input is disposed next; repeated calls do nothing.</summary>
    public void Release()
    {
        _bytesRead = BytesRead();
        _input = null;
    }

    /// <summary>Starts a phase, a sheet, or an export table and reports it; a failure of the callback is thrown.</summary>
    /// <param name="phase">The new phase.</param>
    /// <param name="sheetName">The sheet of a multi-sheet call; <see langword="null" /> for single-table calls.</param>
    public void Begin(
        TabularProgressPhase phase,
        TabularSheetName? sheetName
    )
    {
        // WHY: The counters an export table reported so far stay with the call; the next table counts from zero.
        _readDone += _readOpen;
        _readOpen = 0;
        _writtenDone += _writtenOpen;
        _writtenOpen = 0;
        _rejectedDone += _rejectedOpen;
        _rejectedOpen = 0;
        _phase = phase;
        _sheetName = sheetName;
        _steps = 0;
        Send(Snapshot());
        ThrowIfFailed();
    }

    /// <summary>
    /// Counts one record of a pass; every <see cref="TabularProgress.RowInterval" /> records it reports. A failure of
    /// the callback is thrown, also one a write target kept.
    /// </summary>
    public void Record()
    {
        if (++_steps >= TabularProgress.RowInterval)
        {
            _steps = 0;
            Send(Snapshot());
        }

        ThrowIfFailed();
    }

    /// <summary>Counts one record of an export table with the counters of the table so far.</summary>
    /// <param name="read">The records the table read from its source.</param>
    /// <param name="written">The rows the table wrote.</param>
    public void Exported(
        long read,
        long written
    )
    {
        _readOpen = read;
        _writtenOpen = written;
        Record();
    }

    /// <summary>
    /// Reports the counters of a write target after a commit group or batch completed; a failure of the callback is
    /// kept, because the write target must finish its table.
    /// </summary>
    /// <param name="imported">The rows of the table the target counts as imported.</param>
    /// <param name="rejected">The rows of the table the target rejected.</param>
    public void Written(
        long imported,
        long rejected
    )
    {
        _writtenOpen = imported;
        _rejectedOpen = rejected;
        SendAfterWork(Snapshot());
    }

    /// <summary>Takes the final outcome of a write target for a table; the next table counts from zero.</summary>
    /// <param name="imported">The rows of the table the target counts as imported.</param>
    /// <param name="rejected">The rows of the table the target rejected.</param>
    public void EndWrite(
        long imported,
        long rejected
    )
    {
        _writtenDone += imported;
        _rejectedDone += rejected;
        _writtenOpen = 0;
        _rejectedOpen = 0;
    }

    /// <summary>
    /// Takes a failure of the callback that was not thrown yet; the run records it as its fatal error. Later calls
    /// return <see langword="null" />.
    /// </summary>
    public TabularError? TakeFailure()
    {
        if (_failure is null || _failureTaken)
        {
            return null;
        }

        _failureTaken = true;

        return _failure;
    }

    /// <summary>
    /// Reports the end of the call with the counters of its report. Returns the error of a callback that failed now,
    /// which the run adds to the report without changing its outcome; <see langword="null" /> otherwise and when the
    /// callback failed before.
    /// </summary>
    /// <param name="rowsRead">The rows read of the report.</param>
    /// <param name="rowsRejected">The rows rejected of the report.</param>
    /// <param name="rowsWritten">The rows imported or written of the report.</param>
    public TabularError? Complete(
        long rowsRead,
        long rowsRejected,
        long rowsWritten
    )
    {
        if (_failure is not null)
        {
            return null;
        }

        _phase = TabularProgressPhase.Completed;
        _sheetName = null;
        SendAfterWork(
            new TabularProgress(
                TabularProgressPhase.Completed,
                rowsRead,
                rowsRejected,
                rowsWritten,
                BytesRead(),
                _totalBytes,
                null));

        return TakeFailure();
    }

    private static TabularError Failed() => TabularError.Create(
        TabularErrorCodes.Callback.Failed,
        TabularErrorKind.Technical,
        "The progress callback threw an exception.");

    private TabularProgress Snapshot()
    {
        var read = _readDone + _readOpen;
        var rejected = _rejectedDone + _rejectedOpen;

        // WHY: Lists are read by index throughout Tabular; foreach is kept for arrays, spans, and sequences.
        // ReSharper disable once ForCanBeConvertedToForeach
        for (var tableIndex = 0; tableIndex < _tables.Count; tableIndex++)
        {
            var table = _tables[tableIndex];
            read += table.RowsRead;
            rejected += table.RowsRejected;
        }

        return new TabularProgress(
            _phase,
            read,
            rejected,
            _writtenDone + _writtenOpen,
            BytesRead(),
            _totalBytes,
            _sheetName);
    }

    private long? BytesRead() => _input?.Position - _inputStart ?? _bytesRead;

    /// <summary>Calls the callback unless it failed before; a cancellation of the call it throws passes on.</summary>
    private void Send(
        TabularProgress progress
    )
    {
        if (_failure is not null)
        {
            return;
        }

        try
        {
            _progress.Report(progress);
        }
        catch (Exception exception) when (Callbacks.Failed(exception, _cancellationToken))
        {
            _failure = Failed();
        }
    }

    /// <summary>Calls the callback after finished work, which a cancellation it throws must not interrupt.</summary>
    private void SendAfterWork(
        TabularProgress progress
    )
    {
        try
        {
            Send(progress);
        }

        // WHY: The call is canceled already; the run sees that at its next check, and the work this report follows,
        // such as a commit, must still be counted.
        catch (OperationCanceledException) when (_cancellationToken.IsCancellationRequested) { }
    }

    private void ThrowIfFailed()
    {
        if (TakeFailure() is { } failure)
        {
            throw TabularResourceException.ProgressFailed(failure);
        }
    }
}
