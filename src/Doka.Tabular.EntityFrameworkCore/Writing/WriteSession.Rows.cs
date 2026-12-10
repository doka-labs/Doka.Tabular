namespace Doka.Tabular.EntityFrameworkCore;

internal sealed partial class WriteSession
{
    /// <summary>Writes the rows of one table according to strategy and transaction mode.</summary>
    public async Task<WriteResult> WriteAsync(
        IReadOnlyList<RowWork> rows,
        IReadOnlyList<BoundTarget> targets,
        ImportSinkWrite write,
        CancellationToken cancellationToken
    )
    {
        var result = new WriteResult();
        var strict = write.Strategy == ImportStrategy.Strict;
        List<(int Index, bool Skipped)> group = [];
        try
        {
            if (Joined && (!_importSavepointSet || Options.TransactionPerSheet))
            {
                await _transaction!
                    .CreateSavepointAsync(ImportSavepoint, cancellationToken)
                    .ConfigureAwait(false);

                _importSavepointSet = true;
                _tablesInImportSavepoint = 0;
            }

            if (Joined)
            {
                _tablesInImportSavepoint++;
            }

            if (!await WriteRowsAsync(rows, targets, strict, group, result, cancellationToken)
                .ConfigureAwait(false))
            {
                return result;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            result.Canceled = true;
        }

        // WHY: The requested cancellation is caught above. EF passes exceptions of interceptors, providers, and
        // factories through unchanged, so any other exception is a failure of the database operation.
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            result.Fatal = TabularError.Create(
                TabularErrorCodes.Persistence.OperationFailed,
                TabularErrorKind.Technical,
                "A transaction or savepoint operation failed.");
        }

        await FinishTableAsync(write, strict, group, result)
            .ConfigureAwait(false);

        return result;
    }

    /// <summary>Writes the rows; <see langword="false" /> when a failed group commit already ended the table.</summary>
    private async Task<bool> WriteRowsAsync(
        IReadOnlyList<RowWork> rows,
        IReadOnlyList<BoundTarget> targets,
        bool strict,
        List<(int Index, bool Skipped)> group,
        WriteResult result,
        CancellationToken cancellationToken
    )
    {
        var groupSize = strict
            ? int.MaxValue
            : Options.CommitGroupSize;

        var rowSavepoints = Joined || strict || groupSize > 1;

        // WHY: Indexed access reads the list without an enumerator through the interface.
        // ReSharper disable once ForCanBeConvertedToForeach
        for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            var row = rows[rowIndex];
            if (cancellationToken.IsCancellationRequested)
            {
                result.Canceled = true;

                return true;
            }

            // WHY: A confirmed commit of an earlier group says nothing about an error of a later row, also not about
            // one while its transaction starts.
            result.CommitConfirmed = false;
            await BeginTransactionAsync(cancellationToken)
                .ConfigureAwait(false);

            var outcome = await ExecuteRowAsync(row, targets, rowSavepoints, cancellationToken)
                .ConfigureAwait(false);

            if (!Take(outcome, result))
            {
                // WHY: Written parts of a row whose reset failed stay in the open group; its rollback then covers them,
                // and an unconfirmed rollback counts the row as uncertain.
                if (outcome.ResetUnconfirmed)
                {
                    group.Add((row.Index, false));
                }

                return true;
            }

            // WHY: A saved row belongs to the open group before the cancellation is checked; its rollback then
            // covers it, and an unconfirmed rollback counts it as uncertain.
            if (outcome.Error is null)
            {
                group.Add((row.Index, outcome.Skipped));
            }

            // WHY: A cancellation during a row, accepted or rejected, must not let the open group commit afterwards.
            if (cancellationToken.IsCancellationRequested)
            {
                result.Canceled = true;

                return true;
            }

            if (outcome.Error is not null)
            {
                continue;
            }

            if (!strict
                && !Joined
                && group.Count >= groupSize
                && !await CommitGroupAsync(group, result)
                    .ConfigureAwait(false))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Starts the own transaction of the next rows, unless one is open or the import joins one.</summary>
    private async Task BeginTransactionAsync(
        CancellationToken cancellationToken
    )
    {
        if (Joined || _transaction is not null)
        {
            return;
        }

        _transaction = Options.IsolationLevel is { } level
            ? await Context!
                .Database
                .BeginTransactionAsync(level, cancellationToken)
                .ConfigureAwait(false)
            : await Context!
                .Database
                .BeginTransactionAsync(cancellationToken)
                .ConfigureAwait(false);
    }

    /// <summary>Records a row outcome; <see langword="false" /> when cancellation or a fatal error ends the table.</summary>
    private static bool Take(
        RowOutcome outcome,
        WriteResult result
    )
    {
        if (outcome.Canceled)
        {
            result.Canceled = true;

            return false;
        }

        if (outcome.Fatal is not null)
        {
            result.Fatal = outcome.Fatal;

            return false;
        }

        if (outcome.Error is not null)
        {
            result.Errors.Add(outcome.Error);
            result.RowsRejected++;
        }

        return true;
    }

    private async Task<RowOutcome> ExecuteRowAsync(
        RowWork row,
        IReadOnlyList<BoundTarget> targets,
        bool savepoint,
        CancellationToken cancellationToken
    )
    {
        var context = Context!;
        if (savepoint)
        {
            await _transaction!
                .CreateSavepointAsync(RowSavepoint, cancellationToken)
                .ConfigureAwait(false);
        }

        using var tracking = new RowTracking(context);

        // WHY: Several targets may write the same entity type; a database error belongs to the target whose entity it
        // names, not to the first target of that type.
        var owners = new Dictionary<object, BoundTarget>(ReferenceEqualityComparer.Instance);
        try
        {
            var (skipped, failure) = await ApplyTargetsAsync(
                    context,
                    row,
                    targets,
                    owners,
                    tracking,
                    _matches,
                    cancellationToken)
                .ConfigureAwait(false);

            failure ??= await SaveAsync(context, targets, owners, row.Location, cancellationToken)
                .ConfigureAwait(false);

            if (failure is { } rejected)
            {
                return await RejectAsync(tracking, savepoint, rejected.Error, rejected.Fatal)
                    .ConfigureAwait(false);
            }

            if (savepoint)
            {
                await ReleaseSavepointAsync()
                    .ConfigureAwait(false);
            }

            tracking.Release();

            return new RowOutcome(skipped, null, null, false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            var rejected = await RejectAsync(tracking, savepoint, null, null)
                .ConfigureAwait(false);

            return rejected with { Canceled = rejected.Fatal is null };
        }

        // WHY: The requested cancellation is caught above. EF passes exceptions of interceptors, providers, and
        // factories through unchanged, so any other exception is a failure of the database operation.
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return await RejectAsync(
                    tracking,
                    savepoint,
                    null,
                    TabularError.Create(
                        TabularErrorCodes.Persistence.OperationFailed,
                        TabularErrorKind.Technical,
                        "A query of a target failed.",
                        row.Location))
                .ConfigureAwait(false);
        }
    }
}
