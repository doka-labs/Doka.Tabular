namespace Doka.Tabular.Excel;

internal sealed partial class WorkbookImportSheet<T>
{
    private sealed partial class Prepared
    {
        /// <summary>
        /// One sheet of the call: its counters, its rows when it has no target, and the reading of the sheet for its
        /// target, from the package that stays open until every sheet is written.
        /// </summary>
        private sealed class Run : SheetRun
        {
            private readonly TableOutcome<T> _outcome;
            private readonly Prepared _owner;
            private readonly ExcelPackage _package;
            private readonly ExcelSheetInfo _sheet;
            private readonly TableStream<T> _table;
            private SinkOutcome<T>? _written;
            private SinkCounts? _writtenCounts;

            public Run(
                Prepared owner,
                TableOutcome<T> outcome,
                TableStream<T> table,
                ExcelPackage package,
                ExcelSheetInfo sheet
            )
            {
                _owner = owner;
                _outcome = outcome;
                _table = table;
                _package = package;
                _sheet = sheet;
            }

            public override TableCounts Counts => new(
                _outcome.RowsRead,
                _outcome.RowsRejected,
                _outcome.HadDataErrors,
                _outcome.Aborted,
                _outcome.Canceled,
                _outcome.SchemaFailed,
                _outcome.Valid.Count);

            public override SinkCounts? Written => _writtenCounts;

            /// <summary>
            /// Writes the sheet while it is read: in one pass, or from a second pass after the check. A checked sheet
            /// that releases no row calls the target without rows, also a strict sheet with errors.
            /// </summary>
            [RequiresDynamicCode(
                "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
            [RequiresUnreferencedCode(
                "Tabular binds the properties and constructors of the mapped types by reflection.")]
            public override async Task<SinkCounts?> WriteAsync(
                ImportSinkWrite write,
                ErrorCollector errors,
                CancellationToken cancellationToken
            )
            {
                if (_owner._sink is null)
                {
                    return null;
                }

                var sink = _owner._sink.Sink;
                write.Progress?.Begin(TabularProgressPhase.Writing, _owner.Name);
                if (_table.NeedsCheck
                    && _table.Release() != TableRelease.Rows)
                {
                    // WHY: A strict target ignores an abort of a sheet it receives no rows of.
                    var readFailed = write.Strategy != ImportStrategy.Strict && _outcome.Aborted;
                    _written = await sink
                        .WriteAsync(new ListRowFeed<T>([], readFailed), write, cancellationToken)
                        .ConfigureAwait(false);

                    return Collect(_written, errors);
                }

                var source = new ExcelSheetSource(_package, _sheet, _owner.ReadSettings, rereads: _table.NeedsCheck);
                await using (source.ConfigureAwait(false))
                {
                    if (await _table
                            .OpenRowsAsync(source)
                            .ConfigureAwait(false) is not { } rows)
                    {
                        return null;
                    }

                    _written = await sink
                        .WriteAsync(rows, write, cancellationToken)
                        .ConfigureAwait(false);

                    await _table
                        .CompleteRowsAsync(rows)
                        .ConfigureAwait(false);

                    var counts = Collect(_written, errors);
                    rows.ThrowFailure();

                    return counts;
                }
            }

            public override async Task<SinkCounts?> AbandonAsync(
                ErrorCollector errors
            )
            {
                if (_owner._sink is null)
                {
                    return null;
                }

                _written = await _owner
                    ._sink
                    .Sink
                    .AbandonAsync()
                    .ConfigureAwait(false);

                return Collect(_written, errors);
            }

            public override object Report(
                ReportStatus status,
                SinkCounts? written,
                bool releaseItems,
                TabularReportDiagnostics diagnostics
            )
            {
                var released = _owner._sink is null
                    ? ValidRows(releaseItems)
                    : null;

                var items = released is null
                    ? _written?.Items
                    : released
                        .Select(row => row.Item)
                        .ToList();

                var locations = released is null
                    ? _written?.ItemLocations
                    : _owner._includeItemLocations
                        ? released
                            .Select(row => row.Location)
                            .ToList()
                        : null;

                var imported = _owner._sink is null
                    ? items!.Count
                    : written?.RowsImported ?? 0;

                var counts = Counts;
                var data = new ImportReportData(
                    status,
                    counts is { Aborted: false, Canceled: false, SchemaFailed: false }
                    && written is not ({ Failed: true } or { Canceled: true }),
                    counts.RowsRead,
                    imported,
                    counts.RowsRejected + (written?.RowsRejected ?? 0),
                    written?.RowsSkipped ?? 0,
                    written?.RowsPendingCommit ?? 0,
                    written?.RowsUncertain ?? 0,
                    [],
                    0,
                    0,
                    null,
                    diagnostics,
                    null)
                {
                    RejectedRecordLocations = _outcome.RejectedRecordLocations,
                };

                return new ImportReport<T>(data, items, locations);
            }

            /// <summary>The valid rows of an import without sink, or none when they are not released.</summary>
            private List<ImportedRow<T>> ValidRows(
                bool release
            ) => release
                ? _outcome.Valid
                : [];

            private SinkCounts Collect(
                SinkOutcome<T> outcome,
                ErrorCollector errors
            )
            {
                // WHY: Lists are read by index throughout Tabular; foreach is kept for arrays, spans, and sequences.
                // ReSharper disable once ForCanBeConvertedToForeach
                for (var errorIndex = 0; errorIndex < outcome.Errors.Count; errorIndex++)
                {
                    var error = outcome.Errors[errorIndex];
                    errors.Add(error);
                }

                _outcome.ListRejected(outcome.RejectedRecords);
                _outcome.Progress?.EndWrite(outcome.RowsImported, outcome.RowsRejected);
                if (outcome.Fatal is not null)
                {
                    errors.AddFatal(outcome.Fatal);
                }

                // WHY: A technical end of the writing phase fails the sheet; one after a confirmed commit does not.
                return _writtenCounts = new SinkCounts(
                    outcome.RowsImported,
                    outcome.RowsPendingCommit,
                    outcome.RowsSkipped,
                    outcome.RowsUncertain,
                    outcome.RowsRejected,
                    outcome.Errors.Count > 0 || outcome.Fatal is not null || outcome.RowsRejected > 0,
                    outcome.Canceled,
                    outcome.CommitConfirmed,
                    outcome.Fatal is not null && !outcome.CommitConfirmed,
                    outcome.ScopeRolledBack,
                    outcome.PersistenceUncertain);
            }
        }
    }
}
