namespace Doka.Tabular.Excel;

internal sealed partial class WorkbookImportRun
{
    /// <summary>
    /// Writes one sheet with its own transaction scope while it is read; <see langword="false" /> stops the call. A
    /// failure of reading during the write keeps the outcome of the target for the sheet report and is rethrown.
    /// </summary>
    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    private async Task<bool> WriteSheetAsync(
        SheetRun run,
        int index
    )
    {
        try
        {
            _written[index] = await run
                .WriteAsync(new ImportSinkWrite(_strategy, true, _reporter), _errors, _cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _written[index] = run.Written;
            if (_written[index] is { ScopeRolledBack: true })
            {
                RolledBackEarlier(index);
            }

            _statuses[index] = ReportStatus.Failed;

            throw;
        }

        _statuses[index] = SheetStatus(run.Counts, _written[index]);
        if (_written[index] is { ScopeRolledBack: true })
        {
            RolledBackEarlier(index);
        }

        if (_written[index] is { Canceled: true }
            || run.Counts.Canceled)
        {
            _canceled = true;

            return false;
        }

        return !run.Counts.Aborted && _errors.Fatal is null;
    }

    /// <summary>Writes all sheets in one transaction; the first failing sheet abandons every earlier one.</summary>
    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    private async Task WriteSharedAsync()
    {
        var lastWriter = _prepared.FindLastIndex(sheet => sheet.Sink is not null);
        for (var index = 0; index < _prepared.Count; index++)
        {
            try
            {
                _written[index] = await _runs[index]!
                    .WriteAsync(
                        new ImportSinkWrite(_strategy, index == lastWriter, _reporter),
                        _errors,
                        _cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                // WHY: A failure of the second pass over this sheet ends the shared transaction like a failing sheet.
                _written[index] = _runs[index]!.Written;
                await AbandonAsync(index)
                    .ConfigureAwait(false);

                throw;
            }

            // WHY: When the last writer confirmed the commit of the shared transaction, every earlier sheet is stored;
            // an error after the commit, such as a failing release, must not abandon them.
            if (_written[index] is { CommitConfirmed: true }
                && (_written[index] is { HadErrors: true } || _errors.Fatal is not null))
            {
                Array.Fill(_statuses, ReportStatus.Succeeded, 0, index + 1);
                Array.Fill(_statuses, ReportStatus.NotStarted, index + 1, _statuses.Length - index - 1);

                return;
            }

            // WHY: A second pass that found an error the first did not has made the target discard the transaction.
            if (_written[index] is { HadErrors: true } or { Canceled: true }
                || _runs[index]!.Counts.HasErrors
                || _errors.Fatal is not null)
            {
                await AbandonAsync(index)
                    .ConfigureAwait(false);

                return;
            }

            _statuses[index] = ReportStatus.Succeeded;
        }
    }

    private ReportStatus SheetStatus(
        TableCounts counts,
        SinkCounts? written
    ) => new ImportStatusFacts(
        Canceled: counts.Canceled || written is { Canceled: true },
        Failed: counts.Aborted || counts.SchemaFailed || written is { Failed: true },
        GateStopped: false,
        Skipped: false,
        HadErrors: counts.HasErrors || written is { HadErrors: true },
        ErrorsFail: _strategy == ImportStrategy.Strict).Decide();
}
