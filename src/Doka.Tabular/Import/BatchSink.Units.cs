namespace Doka.Tabular;

internal sealed partial class BatchSink<T, TBatch>
{
    /// <summary>
    /// Ends the table: abandons after an error or a failed read, keeps a strict unit open for a later sheet, or
    /// completes and reports the progress.
    /// </summary>
    private async Task FinishTableAsync(
        IImportRowFeed<T> rows,
        ImportSinkWrite write,
        bool strict,
        BatchProgress progress
    )
    {
        if (!progress.Continues
            || rows.ReadFailed
            || (strict && progress.Rejected.Count > 0))
        {
            await AbandonOpenAsync(progress)
                .ConfigureAwait(false);

            return;
        }

        if (_unit is null
            || !_session.Open)
        {
            return;
        }

        if (strict && !write.IsLastTable)
        {
            // WHY: As in a shared EF Core transaction, the rows of an earlier sheet count as imported until a later
            // sheet abandons the unit; the last sheet completes the rows of every sheet at once.
            _tentative += progress.Open;
            progress.Imported += progress.Open;
            progress.Open = 0;

            return;
        }

        await CompleteAsync(progress)
            .ConfigureAwait(false);

        if (progress.CommitConfirmed)
        {
            write.Progress?.Written(progress.Imported, progress.Rejected.Count);
        }
    }

    /// <summary>Confirms the open rows; a failure of the writer leaves them uncertain and ends the run.</summary>
    private async Task CompleteAsync(
        BatchProgress progress
    )
    {
        if (_unit is not null)
        {
            _session.Open = false;
            try
            {
                await _unit
                    .CompleteAsync()
                    .ConfigureAwait(false);
            }

            // WHY: Nothing tells a rejected completion from one that failed after the rows were stored, so every
            // failure is uncertain, like a failed EF Core commit.
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                _session.CommitUnknown = true;
                progress.OpenUncertain();
                progress.Fatal = TabularError.Create(
                    TabularErrorCodes.Persistence.CommitUnknown,
                    TabularErrorKind.Technical,
                    "The outcome of completing the written rows is unknown; clarify the state before repeating the import.");

                return;
            }
        }

        progress.CommitConfirmed = true;
        progress.Imported += progress.Open;
        _final += progress.Open;
        progress.Open = 0;
    }

    /// <summary>
    /// Discards the open rows. A delegate cannot take a batch back, so its failed batch is uncertain; an
    /// abandonment that fails leaves the open rows uncertain and ends the run.
    /// </summary>
    private async Task AbandonOpenAsync(
        BatchProgress progress
    )
    {
        if (_unit is null)
        {
            if (progress.Open > 0)
            {
                progress.OpenUncertain();
            }

            return;
        }

        if (!_session.Open)
        {
            return;
        }

        _session.Open = false;
        try
        {
            await _unit
                .AbandonAsync()
                .ConfigureAwait(false);
        }

        // WHY: Any exception of the writer leaves it open whether the rows were discarded.
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _session.RollbackUnconfirmed = true;
            progress.OpenUncertain();
            progress.Fatal ??= TabularError.Create(
                TabularErrorCodes.Persistence.RollbackUnknown,
                TabularErrorKind.Technical,
                "Abandoning the written rows was not confirmed.");

            return;
        }

        progress.Open = 0;
    }
}
