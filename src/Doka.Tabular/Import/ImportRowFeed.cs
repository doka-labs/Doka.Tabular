using System.Runtime.ExceptionServices;

namespace Doka.Tabular;

/// <summary>
/// The rows a <see cref="TableReader{TItem}" /> returns, passed to a write target while the table is read. An
/// exception while reading ends the rows instead of reaching the target, which would take it for its own failure; the
/// run rethrows it once the target has finished the table.
/// </summary>
internal sealed class ImportRowFeed<TItem> : IImportRowFeed<TItem>
{
    private readonly CancellationToken _cancellationToken;
    private readonly TableOutcome<TItem> _outcome;
    private readonly TableReader<TItem> _reader;
    private ExceptionDispatchInfo? _failure;
    private bool _open;

    /// <summary>Creates the rows of a started reader.</summary>
    /// <param name="reader">The reader whose header step has run.</param>
    /// <param name="started">Whether the header step left data rows to read.</param>
    /// <param name="outcome">The counters and flags of the table.</param>
    /// <param name="strict">Whether an error of the second pass invalidates the passed rows.</param>
    /// <param name="cancellationToken">The token of the call, which tells a requested cancellation from a failure.</param>
    public ImportRowFeed(
        TableReader<TItem> reader,
        bool started,
        TableOutcome<TItem> outcome,
        bool strict,
        CancellationToken cancellationToken
    )
    {
        _reader = reader;
        _open = started;
        _outcome = outcome;
        Strict = strict;
        _cancellationToken = cancellationToken;
    }

    private bool Strict { get; }

    public bool ReadFailed => _outcome.Aborted || (Strict && _reader.FoundNewErrors);

    public bool Canceled => _outcome.Canceled;

    public ImportedRow<TItem> Current => _reader.Current;

    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    public async Task<bool> MoveNextAsync()
    {
        if (!_open)
        {
            return false;
        }

        try
        {
            if (await _reader
                .ReadNextAsync()
                .ConfigureAwait(false))
            {
                return true;
            }
        }

        // WHY: The exception belongs to reading, not to the target; it is kept and rethrown after the target has
        // ended the table, so that the target discards its open rows as after a parser abort.
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _failure = ExceptionDispatchInfo.Capture(exception);
            ImportEngine.MarkThrown(_outcome, _cancellationToken);
        }

        _open = false;

        return false;
    }

    /// <summary>
    /// Reads the records the target did not take after it ended early, so that errors and counters cover the whole
    /// table as when the table was read before writing; a cancellation still ends it.
    /// </summary>
    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    public async Task DrainAsync()
    {
        while (await MoveNextAsync()
            .ConfigureAwait(false))
        {
            // WHY: The rows of a table whose target ended are read for their errors and counters only.
        }
    }

    /// <summary>Rethrows the exception that ended reading, if any.</summary>
    public void ThrowFailure() => _failure?.Throw();
}
