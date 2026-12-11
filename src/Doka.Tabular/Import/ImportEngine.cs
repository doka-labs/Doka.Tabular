namespace Doka.Tabular;

/// <summary>Reads one table into its valid rows; duplicate keys are resolved per table.</summary>
internal static class ImportEngine
{
    /// <summary>
    /// Reads one table into <paramref name="outcome" />, which the caller owns, so that the rows and counters read
    /// before a technical abort stay with the caller.
    /// </summary>
    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    public static async Task ReadTableAsync<TItem>(
        IRecordSource source,
        ImportPlan<TItem> plan,
        TableOutcome<TItem> outcome,
        ErrorCollector errors,
        CancellationToken cancellationToken
    )
    {
        if (cancellationToken.IsCancellationRequested)
        {
            outcome.Canceled = true;

            return;
        }

        var keys = plan.Settings.AllKeys.ToList();

        var reader = new TableReader<TItem>(source, plan, outcome, errors, keepsRejected: false, cancellationToken);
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
                outcome.Valid.Add(reader.Current);
            }
        }
        catch
        {
            // WHY: A technical abort keeps the rows checked so far, except with a source key, whose duplicate overview
            // is then incomplete; a thrown cancellation of the call ends the table like a cancellation between rows.
            MarkThrown(outcome, cancellationToken);
            if (keys.Count > 0)
            {
                outcome.Valid.Clear();
            }

            throw;
        }

        if (keys.Count > 0)
        {
            ApplySourceKeys(keys, source, plan, outcome, errors, cancellationToken);
        }
    }

    /// <summary>Records how an exception ended the reading of a table: as cancellation of the call or as abort.</summary>
    public static void MarkThrown<TItem>(
        TableOutcome<TItem> outcome,
        CancellationToken cancellationToken
    )
    {
        if (cancellationToken.IsCancellationRequested)
        {
            outcome.Canceled = true;
        }
        else
        {
            outcome.Aborted = true;
        }
    }

    /// <summary>
    /// Counts the rows the duplicate check rejected and records how it ended. Returns the positions of the rejected
    /// rows, or <see langword="null" /> when the unfinished check releases no row of the table.
    /// </summary>
    public static bool[]? ApplyKeyCheck<TItem>(
        SourceKeyCheck check,
        TableOutcome<TItem> outcome,
        ErrorCollector errors
    )
    {
        var (end, rejected) = check.Resolve(errors);
        for (var position = 0; position < rejected.Length; position++)
        {
            if (!rejected[position])
            {
                continue;
            }

            var (rowNumber, recordNumber) = check.RowAt(position);
            outcome.Reject(recordNumber, rowNumber);
            outcome.HadDataErrors = true;
        }

        switch (end)
        {
            case KeyCheckEnd.Applied:
                return rejected;
            case KeyCheckEnd.Canceled:
                // WHY: An unfinished duplicate check releases no row of the table; the rows already rejected with a
                // reported error still count.
                outcome.Canceled = true;

                return null;
            case KeyCheckEnd.Failed:
                outcome.Aborted = true;

                return null;
            default:
                throw new UnreachableException($"The key check end {end} is not handled.");
        }
    }

    /// <summary>
    /// Checks the valid rows of the table against every source key; an unfinished check releases no row of the table.
    /// </summary>
    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    private static void ApplySourceKeys<TItem>(
        IReadOnlyList<TabularSourceKey> keys,
        IRecordSource source,
        ImportPlan<TItem> plan,
        TableOutcome<TItem> outcome,
        ErrorCollector errors,
        CancellationToken cancellationToken
    )
    {
        if (outcome.Aborted)
        {
            // WHY: After an abort the duplicate overview is incomplete; no row of the table is released.
            outcome.Valid.Clear();

            return;
        }

        var check = new SourceKeyCheck(keys, plan.Shape.Roles, source.SheetName, cancellationToken);

        // WHY: Lists are read by index throughout Tabular; foreach is kept for arrays, spans, and sequences.
        // ReSharper disable once ForCanBeConvertedToForeach
        for (var rowIndex = 0; rowIndex < outcome.Valid.Count; rowIndex++)
        {
            var row = outcome.Valid[rowIndex];
            check.Stage(row.Item!, row.RowNumber, row.RecordNumber);
        }

        if (ApplyKeyCheck(check, outcome, errors) is not { } rejected)
        {
            outcome.Valid.Clear();

            return;
        }

        var kept = 0;
        for (var position = 0; position < rejected.Length; position++)
        {
            if (!rejected[position])
            {
                outcome.Valid[kept++] = outcome.Valid[position];
            }
        }

        outcome.Valid.RemoveRange(kept, outcome.Valid.Count - kept);
    }
}
