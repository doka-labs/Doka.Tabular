namespace Doka.Tabular;

internal sealed partial class ImportRun<TItem>
{
    /// <summary>
    /// Whether the table is checked in a first pass and read again for the write target. That needs an input that can
    /// be read twice: one the format or the import journal buffers anyway, a seekable stream at its start, or a copy
    /// that may spill to a temporary file without a temporary-file budget, so that the copy adds no limit error.
    /// </summary>
    private bool TwoPasses(
        Stream input
    ) => _sink is not null
        && TableStream<TItem>.NeedsCheckFor(_settings)
        && (_format.NeedsSeekableInput
            || _sink.RequiresInputHash
            || input is { CanSeek: true, Position: 0 }
            || _limits is { AllowSpill: true, MaxTemporaryBytes: null });

    /// <summary>Reads the table into memory and writes its valid rows; a strict import with errors writes nothing.</summary>
    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    private async Task ReadIntoMemoryAsync(
        ImportPlan<TItem> plan,
        IRecordSource source
    )
    {
        _reporter?.Begin(TabularProgressPhase.Reading, null);
        await ImportEngine
            .ReadTableAsync(source, plan, _outcome, _errors, _cancellationToken)
            .ConfigureAwait(false);

        _canceled = _outcome.Canceled;
        if (_sink is null || _canceled)
        {
            return;
        }

        var rows = Strict && (_outcome.HadDataErrors || _outcome.Aborted || _outcome.SchemaFailed)
            ? []
            : _outcome.Valid;

        if (rows.Count == 0 && Strict)
        {
            return;
        }

        _reporter?.Begin(TabularProgressPhase.Writing, null);
        Collect(
            await _sink
                .WriteAsync(
                    new ListRowFeed<TItem>(rows, _outcome.Aborted),
                    new ImportSinkWrite(_settings.Strategy, true, _reporter),
                    _cancellationToken)
                .ConfigureAwait(false));
    }

    /// <summary>
    /// Writes the table while it is read: in one pass, or after a first pass that checked it, from a second pass over
    /// the prepared input. A strict import with errors writes nothing.
    /// </summary>
    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    private async Task StreamAsync(
        IImportSink<TItem> sink,
        ImportPlan<TItem> plan,
        IRecordSource source
    )
    {
        var table = new TableStream<TItem>(plan, _outcome, _errors, _cancellationToken);
        if (table.NeedsCheck)
        {
            _reporter?.Begin(TabularProgressPhase.Checking, null);
            await table
                .CheckAsync(source)
                .ConfigureAwait(false);

            _canceled = _outcome.Canceled;
            if (_canceled)
            {
                return;
            }

            switch (table.Release())
            {
                case TableRelease.None:
                    return;
                case TableRelease.Empty:
                    _reporter?.Begin(TabularProgressPhase.Writing, null);
                    Collect(
                        await sink
                            .WriteAsync(
                                new ListRowFeed<TItem>([], _outcome.Aborted),
                                new ImportSinkWrite(_settings.Strategy, true, _reporter),
                                _cancellationToken)
                            .ConfigureAwait(false));

                    return;
                case TableRelease.Rows:
                    break;
                default:
                    throw new UnreachableException("The table release is not handled.");
            }

            source = await ReopenSourceAsync(source)
                .ConfigureAwait(false);
        }

        _reporter?.Begin(TabularProgressPhase.Writing, null);
        if (await table
                .OpenRowsAsync(source)
                .ConfigureAwait(false) is not { } rows)
        {
            _canceled = true;

            return;
        }

        await WriteRowsAsync(sink, table, rows)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Passes the rows to the target; after it returned, the rest of an only pass is read for its errors, then the
    /// errors of the target follow, in the order of reading before writing. An exception of reading is rethrown last.
    /// </summary>
    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    private async Task WriteRowsAsync(
        IImportSink<TItem> sink,
        TableStream<TItem> table,
        ImportRowFeed<TItem> rows
    )
    {
        var written = await sink
            .WriteAsync(rows, new ImportSinkWrite(_settings.Strategy, true, _reporter), _cancellationToken)
            .ConfigureAwait(false);

        await table
            .CompleteRowsAsync(rows)
            .ConfigureAwait(false);

        _canceled |= _outcome.Canceled;
        Collect(written);
        rows.ThrowFailure();
    }

    /// <summary>
    /// Opens the prepared input again from its start for the second pass; the first source and its resources are
    /// released first. The prepared input of a checked table is always seekable; the second pass reads it with the
    /// dialect of the first.
    /// </summary>
    /// <param name="first">The record source of the first pass.</param>
    private async Task<IRecordSource> ReopenSourceAsync(
        IRecordSource first
    )
    {
        if (_sourceResources is not null)
        {
            await _sourceResources
                .DisposeAsync()
                .ConfigureAwait(false);

            _sourceResources = null;
        }

        _prepared!.Stream.Position = 0;
        var (source, _, owned) = await _format
            .ForSecondPass(first)
            .OpenAsync(_prepared, _context, _cancellationToken)
            .ConfigureAwait(false);

        _sourceResources = owned;

        // WHY: The first pass opened the same bytes; a different answer means the input changed while it was read.
        return source ?? throw new IOException("The input could not be opened again for the second pass.");
    }

    /// <summary>
    /// Takes the outcome of the target: its errors, rejected records, fatal error, uncertainty, and cancellation.
    /// </summary>
    private void Collect(
        SinkOutcome<TItem> written
    )
    {
        _written = written;

        // WHY: Lists are read by index throughout Tabular; foreach is kept for arrays, spans, and sequences.
        // ReSharper disable once ForCanBeConvertedToForeach
        for (var errorIndex = 0; errorIndex < written.Errors.Count; errorIndex++)
        {
            var error = written.Errors[errorIndex];
            _errors.Add(error);
        }

        _outcome.ListRejected(written.RejectedRecords);
        _reporter?.EndWrite(written.RowsImported, written.RowsRejected);
        if (written.Fatal is not null)
        {
            _errors.AddFatal(written.Fatal);
        }

        if (written.PersistenceUncertain)
        {
            _scope.PersistenceUncertain();
        }

        _canceled |= written.Canceled;
    }
}
