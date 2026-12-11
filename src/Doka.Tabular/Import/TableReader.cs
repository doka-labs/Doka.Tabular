namespace Doka.Tabular;

/// <summary>
/// Reads the records of one table one at a time, binds, converts, and validates them, and returns each valid row.
/// Errors, rejections, and counters go to the outcome and the collector of the call as the records are read. A second
/// pass over a table that a first pass checked skips the records that pass rejected and counts nothing again.
/// </summary>
internal sealed class TableReader<TItem>
{
    private readonly CancellationToken _cancellationToken;
    private readonly ErrorCollector _errors;
    private readonly List<object> _items;
    private readonly TableOutcome<TItem> _outcome;
    private readonly ImportPlan<TItem> _plan;
    private readonly HashSet<long>? _rejected;
    private readonly RowContext _row;
    private readonly IReadOnlySet<long>? _skipped;
    private readonly IRecordSource _source;
    private bool _ended;
    private long _recordNumber;

    /// <summary>Creates the reader of a first or only pass.</summary>
    /// <param name="source">The records of the table.</param>
    /// <param name="plan">The bound plan of the table.</param>
    /// <param name="outcome">The counters and flags of the table, owned by the caller.</param>
    /// <param name="errors">The errors of the call.</param>
    /// <param name="keepsRejected">Whether to keep the numbers of the rejected records for a second pass.</param>
    /// <param name="cancellationToken">The token of the call; it ends the table between records.</param>
    public TableReader(
        IRecordSource source,
        ImportPlan<TItem> plan,
        TableOutcome<TItem> outcome,
        ErrorCollector errors,
        bool keepsRejected,
        CancellationToken cancellationToken
    ) : this(source, plan, outcome, errors, null, cancellationToken)
    {
        _rejected = keepsRejected
            ? []
            : null;
    }

    /// <summary>Creates the reader of a second pass that skips the records the first pass rejected.</summary>
    /// <param name="source">The records of the table, read again from the start.</param>
    /// <param name="plan">The plan the first pass bound.</param>
    /// <param name="outcome">The counters and flags of the table, filled by the first pass.</param>
    /// <param name="errors">The errors of the call.</param>
    /// <param name="skipped">The numbers of the records the first pass rejected.</param>
    /// <param name="cancellationToken">The token of the call; it ends the table between records.</param>
    public TableReader(
        IRecordSource source,
        ImportPlan<TItem> plan,
        TableOutcome<TItem> outcome,
        ErrorCollector errors,
        IReadOnlySet<long>? skipped,
        CancellationToken cancellationToken
    )
    {
        _source = source;
        _plan = plan;
        _outcome = outcome;
        _errors = errors;
        _skipped = skipped;
        _cancellationToken = cancellationToken;
        _row = new RowContext(source.SheetName, cancellationToken);
        _items = new List<object>(plan.Roles.Count);
    }

    /// <summary>Gets the numbers of the records this pass rejected, when they are kept.</summary>
    public IReadOnlySet<long>? Rejected => _rejected;

    /// <summary>Gets whether a record of a second pass failed although the first pass accepted it.</summary>
    public bool FoundNewErrors { get; private set; }

    private bool SecondPass => _skipped is not null;

    /// <summary>Gets the row the last successful <see cref="ReadNextAsync" /> returned.</summary>
    public ImportedRow<TItem> Current { get; private set; } = null!;

    /// <summary>
    /// Reads the header in a first pass and binds the plan; a second pass skips it, because the plan is bound.
    /// <see langword="false" /> when no data row is to be read.
    /// </summary>
    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    public async Task<bool> StartAsync()
    {
        if (!_plan.NeedsHeader)
        {
            return true;
        }

        var first = await _source
            .ReadAsync(_cancellationToken)
            .ConfigureAwait(false);

        if (first.Kind is RecordReadKind.Fatal or RecordReadKind.BrokenRecord)
        {
            _errors.AddFatal(first.Error!);
            _outcome.Aborted = true;

            return End();
        }

        if (SecondPass)
        {
            return first.Kind == RecordReadKind.Record || End();
        }

        return Bind(first) || End();
    }

    /// <summary>Reads up to the next valid row; <see langword="false" /> at the end, an abort, or a cancellation.</summary>
    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    public async Task<bool> ReadNextAsync()
    {
        while (!_ended)
        {
            if (_cancellationToken.IsCancellationRequested)
            {
                _outcome.Canceled = true;

                return End();
            }

            var read = await _source
                .ReadAsync(_cancellationToken)
                .ConfigureAwait(false);

            switch (read.Kind)
            {
                case RecordReadKind.End:
                    return End();
                case RecordReadKind.Fatal:
                    _errors.AddFatal(read.Error!);
                    _outcome.Aborted = true;

                    return End();
                case RecordReadKind.BrokenRecord:
                    if (Skips(++_recordNumber))
                    {
                        break;
                    }

                    _errors.Add(WithRecordNumber(read.Error!, _recordNumber));
                    RejectRecord(read.BrokenRecordStart);
                    break;
                case RecordReadKind.Record:
                    if (Skips(++_recordNumber))
                    {
                        break;
                    }

                    _row.Start(read.Record!, _recordNumber);
                    if (Take(read.Record!) is { } valid)
                    {
                        Current = valid;
                        _outcome.Progress?.Record();

                        return true;
                    }

                    break;
                default:
                    throw new UnreachableException($"The record read kind {read.Kind} is not handled.");
            }

            // WHY: Every record of either pass counts for the progress once it is processed, so that a report shows
            // its rejection; a valid record counts before it is returned above.
            _outcome.Progress?.Record();
        }

        return false;
    }

    private static TabularError WithRecordNumber(
        TabularError error,
        long recordNumber
    ) => error.WithLocation(
        new TabularErrorLocation
        {
            RowNumber = error.Location.RowNumber,
            RecordNumber = recordNumber,
            ColumnIndex = error.Location.ColumnIndex,
            SheetName = error.Location.SheetName,
        });

    private bool End()
    {
        _ended = true;

        return false;
    }

    /// <summary>
    /// Whether a second pass skips the record, because the first pass rejected it; a first pass counts it as read.
    /// </summary>
    private bool Skips(
        long recordNumber
    )
    {
        if (!SecondPass)
        {
            _outcome.RowsRead++;

            return false;
        }

        return _skipped!.Contains(recordNumber);
    }

    /// <summary>Binds the header; <see langword="false" /> when no data row is to be read.</summary>
    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    private bool Bind(
        RecordReadResult first
    )
    {
        List<TabularError> bindErrors = [];
        try
        {
            _plan.Bind(first.Record, bindErrors, _source.SheetName);
        }
        catch (OperationCanceledException) when (_cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // WHY: NormalizeHeader is application code; a cancellation the call did not request is its failure.
            _errors.AddFatal(
                TabularError.Create(
                    TabularErrorCodes.Callback.Failed,
                    TabularErrorKind.Technical,
                    "NormalizeHeader threw an exception.",
                    new TabularErrorLocation { SheetName = _source.SheetName }));

            _outcome.Aborted = true;

            return false;
        }

        // WHY: Lists are read by index throughout Tabular; foreach is kept for arrays, spans, and sequences.
        // ReSharper disable once ForCanBeConvertedToForeach
        for (var errorIndex = 0; errorIndex < bindErrors.Count; errorIndex++)
        {
            var error = bindErrors[errorIndex];
            _errors.Add(error);
        }

        // WHY: A schema error of the header makes every row unreadable; no data row is processed.
        _outcome.HadDataErrors |= bindErrors.Count > 0;
        _outcome.SchemaFailed = bindErrors.Count > 0;

        return bindErrors.Count == 0 && first.Kind != RecordReadKind.End;
    }

    /// <summary>The valid row of one record, or <see langword="null" /> with its errors reported.</summary>
    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    private ImportedRow<TItem>? Take(
        SourceRecord record
    )
    {
        if (_source.MissingIsStructural
            && _plan.MaxIndex >= record.Cells.Count)
        {
            _row.Errors.Add(
                TabularError.Create(
                    TabularErrorCodes.Schema.MissingColumn,
                    TabularErrorKind.Data,
                    $"The record has {record.Cells.Count} fields; index {_plan.MaxIndex} is mapped.",
                    _row.Location(_plan.MaxIndex)));
        }
        else if (BuildItems(record))
        {
            var combined = _plan.Shape.KeepsItems
                ? [.. _items]
                : _items;

            return new ImportedRow<TItem>(
                _plan.Shape.Combine(combined),
                record.RowNumber,
                _row.RecordNumber,
                _source.SheetName);
        }

        // WHY: Lists are read by index throughout Tabular; foreach is kept for arrays, spans, and sequences.
        // ReSharper disable once ForCanBeConvertedToForeach
        for (var errorIndex = 0; errorIndex < _row.Errors.Count; errorIndex++)
        {
            var error = _row.Errors[errorIndex];
            _errors.Add(error);
        }

        if (_row.Errors.Count > 0)
        {
            RejectRecord(record.RowNumber);
        }

        if (_row.Fatal is not null)
        {
            _errors.AddFatal(_row.Fatal);
            _outcome.Aborted = true;
            End();
        }

        return null;
    }

    /// <summary>Builds the items of every role into the item list; <see langword="false" /> on errors.</summary>
    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    private bool BuildItems(
        SourceRecord record
    )
    {
        _items.Clear();
        var roles = _plan.Roles;

        // WHY: Indexed access reads the list without an enumerator through the interface.
        // ReSharper disable once ForCanBeConvertedToForeach
        for (var index = 0; index < roles.Count; index++)
        {
            if (RecordBuilder.TryBuild(roles[index], record, _row, _plan.Context, out var item))
            {
                _items.Add(item!);
            }

            if (_row.Fatal is not null)
            {
                break;
            }
        }

        return !_row.HasErrors;
    }

    /// <summary>Counts a rejected record; a record a second pass rejects is a new error of the table.</summary>
    private void RejectRecord(
        long? rowNumber
    )
    {
        _outcome.Reject(_recordNumber, rowNumber);
        _outcome.HadDataErrors = true;
        _rejected?.Add(_recordNumber);
        FoundNewErrors |= SecondPass;
    }
}
