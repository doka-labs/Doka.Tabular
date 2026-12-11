namespace Doka.Tabular.Excel;

internal sealed partial class WorkbookImportRun
{
    private async Task AbandonAsync(
        int failed
    )
    {
        for (var earlier = 0; earlier < failed; earlier++)
        {
            _written[earlier] = await _runs[earlier]!
                .AbandonAsync(_errors)
                .ConfigureAwait(false);
        }

        Array.Fill(_statuses, ReportStatus.Failed, 0, failed + 1);
        Array.Fill(_statuses, ReportStatus.NotStarted, failed + 1, _statuses.Length - failed - 1);
        _canceled |= _written[failed] is { Canceled: true };
    }

    /// <summary>
    /// Marks the earlier sheets of the same transaction group as failed, whose pending rows a rollback of the sheet
    /// at <paramref name="rolledBack" /> removed as well.
    /// </summary>
    private void RolledBackEarlier(
        int rolledBack
    )
    {
        var group = _prepared[rolledBack].Sink!.TransactionGroup;
        for (var earlier = 0; earlier < rolledBack; earlier++)
        {
            if (_written[earlier] is { } written
                && ReferenceEquals(_prepared[earlier].Sink?.TransactionGroup, group))
            {
                _written[earlier] = written with
                {
                    RowsPendingCommit = 0,
                    Failed = true,
                };

                _statuses[earlier] = ReportStatus.Failed;
            }
        }
    }

    /// <summary>
    /// Rolls back the shared import scope of an application transaction when the call stops early; the sheets of that
    /// scope then hold no pending rows, or uncertain ones when the rollback is not confirmed.
    /// </summary>
    private async Task AbandonPendingScopesAsync()
    {
        if (Shared)
        {
            return;
        }

        var status = _errors.Fatal is null
            ? ReportStatus.Canceled
            : ReportStatus.Failed;

        List<object> abandoned = [];
        for (var earlier = _prepared.Count - 1; earlier >= 0; earlier--)
        {
            // WHY: Only an application transaction leaves rows pending; with own scopes per sheet they stay.
            if (_written[earlier] is not { RowsPendingCommit: > 0 }
                || _prepared[earlier].Sink is not { TransactionPerSheet: false } sink
                || abandoned.Contains(sink.TransactionGroup))
            {
                continue;
            }

            abandoned.Add(sink.TransactionGroup);
            var rollback = await _runs[earlier]!
                .AbandonAsync(_errors)
                .ConfigureAwait(false);

            // WHY: A rollback that failed may have left the rows in the application transaction.
            var confirmed = rollback is not ({ Failed: true } or { PersistenceUncertain: true });
            for (var member = 0; member <= earlier; member++)
            {
                if (_written[member] is { } written
                    && ReferenceEquals(_prepared[member].Sink?.TransactionGroup, sink.TransactionGroup))
                {
                    _written[member] = written with
                    {
                        RowsPendingCommit = 0,
                        RowsUncertain = written.RowsUncertain
                        + (confirmed
                            ? 0
                            : written.RowsPendingCommit),
                        Canceled = status == ReportStatus.Canceled,
                        Failed = status == ReportStatus.Failed || !confirmed,
                    };

                    _statuses[member] = confirmed
                        ? status
                        : ReportStatus.Failed;
                }
            }
        }
    }

    private static async Task ReleaseAsync(
        ExcelPackage? package,
        PreparedInput? input,
        FileStream? ownedFile
    )
    {
        if (package is not null)
        {
            await package
                .DisposeAsync()
                .ConfigureAwait(false);
        }

        if (input is not null)
        {
            await input
                .DisposeAsync()
                .ConfigureAwait(false);
        }

        if (ownedFile is not null)
        {
            await ownedFile
                .DisposeAsync()
                .ConfigureAwait(false);
        }
    }
}
