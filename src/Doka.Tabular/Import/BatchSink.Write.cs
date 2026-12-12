namespace Doka.Tabular;

internal sealed partial class BatchSink<T, TBatch>
{
    /// <summary>
    /// Writes the rows of one table in batches according to the strategy, each batch as soon as its rows are read;
    /// the rows are no longer taken once the writer ended the table.
    /// </summary>
    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    public async Task<SinkOutcome<T>> WriteAsync(
        IImportRowFeed<T> rows,
        ImportSinkWrite write,
        CancellationToken cancellationToken
    )
    {
        var strict = write.Strategy == ImportStrategy.Strict;
        var progress = new BatchProgress();
        List<ImportedRow<T>> batch = [];
        while (progress.Continues
            && await rows
                .MoveNextAsync()
                .ConfigureAwait(false))
        {
            batch.Add(rows.Current);
            if (batch.Count == _options.BatchSize)
            {
                await WriteBatchAsync(batch, write, progress, cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        // WHY: Reading stops between rows when the call is canceled. After a read abort the last partial batch is the
        // open group of an EF Core partial import, which is discarded; full batches before it stay, like the
        // confirmed commit groups.
        progress.Canceled |= rows.Canceled;
        if (batch.Count > 0
            && progress.Continues
            && !rows.ReadFailed)
        {
            await WriteBatchAsync(batch, write, progress, cancellationToken)
                .ConfigureAwait(false);
        }

        await FinishTableAsync(rows, write, strict, progress)
            .ConfigureAwait(false);

        return progress.Outcome<T>();
    }

    /// <summary>
    /// Writes the collected batch and empties it; completes it when every batch is final or the import is partial, and
    /// reports the progress after a confirmed completion.
    /// </summary>
    private async Task WriteBatchAsync(
        List<ImportedRow<T>> batch,
        ImportSinkWrite write,
        BatchProgress progress,
        CancellationToken cancellationToken
    )
    {
        if (cancellationToken.IsCancellationRequested)
        {
            progress.Canceled = true;

            return;
        }

        if (await WriteRowsAsync(batch, progress, cancellationToken)
                .ConfigureAwait(false)
            && (_unit is null || write.Strategy != ImportStrategy.Strict))
        {
            await CompleteAsync(progress)
                .ConfigureAwait(false);

            if (progress.CommitConfirmed)
            {
                write.Progress?.Written(progress.Imported, progress.Rejected.Count);
            }
        }

        batch.Clear();
    }

    /// <summary>
    /// Writes one batch; <see langword="false" /> when the writer failed, was canceled, or is uncertain.
    /// </summary>
    private async Task<bool> WriteRowsAsync(
        List<ImportedRow<T>> batch,
        BatchProgress progress,
        CancellationToken cancellationToken
    )
    {
        var size = batch.Count;
        var items = new TBatch[size];
        for (var index = 0; index < size; index++)
        {
            items[index] = _project(batch[index]);
        }

        // WHY: Until the writer answers, any row of the batch may be stored; an abandonment then covers it, and an
        // unconfirmed one counts it as uncertain. A confirmed earlier completion says nothing about this batch.
        _session.Open = true;
        progress.Open += size;
        progress.CommitConfirmed = false;
        TabularBatchResult result;
        try
        {
            result = await _write(items, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            progress.Canceled = true;

            return false;
        }

        // WHY: The requested cancellation is caught above; any other exception of the application's writer is a
        // failure of the run, like an exception of an EF Core target.
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            progress.Fatal = TabularError.Create(
                TabularErrorCodes.Callback.Failed,
                TabularErrorKind.Technical,
                "The batch writer threw an exception.");

            return false;
        }

        return Take(result, batch, progress);
    }

    /// <summary>Records the answer of the writer; <see langword="false" /> when it ends the table.</summary>
    private bool Take(
        TabularBatchResult? result,
        List<ImportedRow<T>> batch,
        BatchProgress progress
    )
    {
        // WHY: The result comes from application code that may not use nullable annotations.
        if (result is null
            || !Fits(result.Rejections, batch.Count))
        {
            progress.Fatal = TabularError.Create(
                TabularErrorCodes.Callback.InvalidResult,
                TabularErrorKind.Technical,
                "The batch writer returned no result, a row outside the batch, or a row twice.");

            return false;
        }

        if (result.IsUncertain)
        {
            _session.CommitUnknown = true;
            _session.Open = false;
            progress.OpenUncertain();
            progress.Fatal = TabularError.Create(
                TabularErrorCodes.Persistence.CommitUnknown,
                TabularErrorKind.Technical,
                "The batch writer does not know whether the rows were stored; clarify the state before repeating the import.");

            return false;
        }

        // WHY: Lists are read by index throughout Tabular; foreach is kept for arrays, spans, and sequences.
        // ReSharper disable once ForCanBeConvertedToForeach
        for (var index = 0; index < result.Rejections.Count; index++)
        {
            var rejection = result.Rejections[index];
            var row = batch[rejection.Index];
            progress.Errors.Add(
                TabularError.Create(
                    rejection.Code,
                    TabularErrorKind.Data,
                    "The batch writer rejected the row.",
                    new TabularErrorLocation
                    {
                        RowNumber = row.RowNumber,
                        RecordNumber = row.RecordNumber,
                        SheetName = row.SheetName,
                    }));

            progress.Rejected.Add(new TabularRejectedRecord(row.RecordNumber, row.RowNumber));
        }

        progress.Open -= result.Rejections.Count;

        return true;
    }

    /// <summary>Whether every rejection names a different row of the batch.</summary>
    private static bool Fits(
        IReadOnlyList<TabularBatchRejection> rejections,
        int size
    )
    {
        var seen = new HashSet<int>();

        return rejections.All(rejection => rejection.Index < size && seen.Add(rejection.Index));
    }
}
