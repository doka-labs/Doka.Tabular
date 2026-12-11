namespace Doka.Tabular;

/// <summary>
/// Reads one table for a write target without keeping its rows. A partial import without source key reads the table
/// once while the target writes. A strict import or one with a source key first checks the whole table: every record
/// is converted and validated and the source keys are checked, keeping only the key values and the coordinates of the
/// valid rows; the second pass reads the table again and passes the released rows. Errors, counters, and rejected
/// locations are the same as when the table is read into memory before writing.
/// </summary>
internal sealed class TableStream<TItem>
{
    private readonly CancellationToken _cancellationToken;
    private readonly ErrorCollector _errors;
    private readonly TableOutcome<TItem> _outcome;
    private readonly ImportPlan<TItem> _plan;
    private bool _checked;
    private long _released;
    private HashSet<long> _skipped = [];

    public TableStream(
        ImportPlan<TItem> plan,
        TableOutcome<TItem> outcome,
        ErrorCollector errors,
        CancellationToken cancellationToken
    )
    {
        _plan = plan;
        _outcome = outcome;
        _errors = errors;
        _cancellationToken = cancellationToken;
    }

    /// <summary>Gets whether the table needs a first pass before the first write.</summary>
    public bool NeedsCheck => NeedsCheckFor(_plan.Settings);

    private bool Strict => _plan.Settings.Strategy == ImportStrategy.Strict;

    /// <summary>
    /// Whether an import with these settings reads its tables twice: a strict import writes nothing when any row is
    /// invalid, and a duplicate rejects every occurrence, also the ones before it.
    /// </summary>
    public static bool NeedsCheckFor(
        ImportSettings settings
    ) => settings.Strategy == ImportStrategy.Strict || settings.AllKeys.Any();

    /// <summary>
    /// The first pass: reads, converts, and validates every record and checks the source keys, with the errors and
    /// counters of the table; it keeps the numbers of the rejected records, not the rows.
    /// </summary>
    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    public async Task CheckAsync(
        IRecordSource source
    )
    {
        _checked = true;
        if (_cancellationToken.IsCancellationRequested)
        {
            _outcome.Canceled = true;

            return;
        }

        var keys = _plan.Settings.AllKeys.ToList();

        var check = keys.Count > 0
            ? new SourceKeyCheck(keys, _plan.Shape.Roles, source.SheetName, _cancellationToken)
            : null;

        var reader = new TableReader<TItem>(source, _plan, _outcome, _errors, keepsRejected: true, _cancellationToken);
        try
        {
            if (!await reader
                .StartAsync()
                .ConfigureAwait(false))
            {
                return;
            }

            while (await reader
                .ReadNextAsync()
                .ConfigureAwait(false))
            {
                var row = reader.Current;
                _released++;
                check?.Stage(row.Item!, row.RowNumber, row.RecordNumber);
            }
        }
        catch
        {
            ImportEngine.MarkThrown(_outcome, _cancellationToken);

            throw;
        }

        _skipped = [.. reader.Rejected!];
        if (check is not null)
        {
            ApplyKeys(check);
        }
    }

    /// <summary>What the checked table passes to the write target; the call must not be canceled.</summary>
    public TableRelease Release()
    {
        if (Strict)
        {
            return _outcome.HadDataErrors || _outcome.Aborted || _outcome.SchemaFailed || _released == 0
                ? TableRelease.None
                : TableRelease.Rows;
        }

        return _released == 0
            ? TableRelease.Empty
            : TableRelease.Rows;
    }

    /// <summary>
    /// The rows for the write target: of the second pass over a checked table, which starts at the first record again,
    /// or of the only pass otherwise. <see langword="null" /> when the call is canceled before the only pass.
    /// </summary>
    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    public async Task<ImportRowFeed<TItem>?> OpenRowsAsync(
        IRecordSource source
    )
    {
        if (!_checked
            && _cancellationToken.IsCancellationRequested)
        {
            _outcome.Canceled = true;

            return null;
        }

        var reader = _checked
            ? new TableReader<TItem>(source, _plan, _outcome, _errors, _skipped, _cancellationToken)
            : new TableReader<TItem>(source, _plan, _outcome, _errors, keepsRejected: false, _cancellationToken);

        bool started;
        try
        {
            started = await reader
                .StartAsync()
                .ConfigureAwait(false);
        }
        catch
        {
            ImportEngine.MarkThrown(_outcome, _cancellationToken);

            throw;
        }

        return new ImportRowFeed<TItem>(reader, started, _outcome, _checked && Strict, _cancellationToken);
    }

    /// <summary>
    /// Ends the rows after the target returned: the only pass reads the records the target did not take, so that the
    /// errors and counters cover the whole table; a second pass has counted everything in the first.
    /// </summary>
    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    public Task CompleteRowsAsync(
        ImportRowFeed<TItem> rows
    ) => _checked
        ? Task.CompletedTask
        : rows.DrainAsync();

    /// <summary>Counts the rows the keys rejected; an unfinished check releases no row.</summary>
    private void ApplyKeys(
        SourceKeyCheck check
    )
    {
        if (_outcome.Aborted)
        {
            // WHY: After an abort the duplicate overview is incomplete; no row of the table is released.
            _released = 0;

            return;
        }

        if (ImportEngine.ApplyKeyCheck(check, _outcome, _errors) is not { } rejected)
        {
            _released = 0;

            return;
        }

        for (var position = 0; position < rejected.Length; position++)
        {
            if (rejected[position])
            {
                _skipped.Add(
                    check.RowAt(position)
                        .RecordNumber);

                _released--;
            }
        }
    }
}
