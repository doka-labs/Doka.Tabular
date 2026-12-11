---
id: D-033
status: implemented
date: 2026-12-11
decision-makers: ["Dominic Kalkbrenner"]
consulted: []
informed: ["@doka-labs/core-maintainers"]
scope: "How an import or export tells the application how far it got while it runs"
supersedes: []
superseded-by: []
amends: []
amended-by: []
madr-version: "4.0.0"
doka-profile-version: "1.0"
---

# D-033 -- Progress reporting for imports and exports

## Context and Problem Statement

An import of a large file into a database or an export of a large query runs
for minutes, and the application learns nothing about it until the report
arrives. A user interface cannot show a progress bar, and a service cannot log
how far a long run got. Since
[D-032](D-032-imports-into-a-target-read-while-writing-in-one-or-two-passes.md)
a table into a write target is read once while writing or checked in a first
pass and written in a second, and workbooks read and write sheet by sheet, so
"how far" has several steps. The application needs the step, the counters of
the report so far, and the position in the input where it is known, without
costs for calls that do not ask for it.

## Decision Drivers

- The final counters are the counters of the report
  ([D-012](D-012-import-and-export-reports.md)); progress never contradicts it.
- A report every row would cost more than the work of a short row; the number
  of reports is bounded.
- A call without progress keeps its allocations and its per-row work.
- An exception of application code has one rule in the library: it is the
  failure of the call with `tabular.callback.failed`, never swallowed.
- Progress is per call: the same prepared format instance serves concurrent
  calls with different receivers
  ([D-013](D-013-common-entry-point-and-per-call-options.md)).

## Considered Options

- IProgress of a public report struct in the call options
- Events or a progress interface on the format instance
- Progress entries in the log through the logger of the format

## Decision Outcome

Chosen option: "IProgress of a public report struct in the call options",
because it is the standard .NET contract for progress, belongs to one call, and
costs nothing when it is not set.

### Consequences

- Good, because `Progress` in `CsvImportOptions`, `CsvExportOptions`,
  `ExcelImportOptions`, `ExcelExportOptions`, `ExcelWorkbookImportOptions`,
  `ExcelWorkbookExportOptions`, `TabularImportOptions`, and
  `TabularExportOptions` takes any `IProgress<TabularProgress>`; in the common
  options the value of the inner format options wins, as for the other call
  options.
- Good, because `TabularProgress` is a read-only struct with `Phase`,
  `RowsRead`, `RowsRejected`, `RowsWritten`, `BytesRead`, `TotalBytes`, and
  `SheetName`, so a report allocates nothing.
- Good, because the reports are bounded: one at each phase or sheet change, one
  after every `TabularProgress.RowInterval` (1000) records of a pass, one after
  each commit group of an EF Core target or completed batch of a batch
  destination, and exactly one `Completed` report whose counters equal the
  report.
- Good, because an exception of the callback ends the call with
  `tabular.callback.failed` like any application function, and the rows a
  target confirmed before stay as after a technical abort.
- Bad, because a commit group or batch of one row reports after every row; the
  application chose that unit and gets a report per unit.
- Bad, because a format instance cannot carry a default progress: a progress in
  `CsvFormatOptions.Import` or `.Export` or in `ExcelFormatOptions.Import` or
  `.Export` is a configuration error of every call of that instance, so a
  shared instance never reports one call to the receiver of another.
- Neutral, because `BytesRead` exists only for CSV, whose records are read in
  input order; an Excel package reads its parts at their places in the archive.

### Confirmation

- Performed 2026-12-11: `ProgressTests` with the partials `Failures`,
  `Exports`, and `Workbooks` passes for CSV and Excel. It checks the phases
  `Reading` and `Completed` without target, with reports at 0, 1000, and 2000
  of 2500 records and none between for 999; counters that never decrease with
  rejected records and a `Completed` report equal to `RowsRead`,
  `RowsRejected`, and `RowsImported`; `Checking`, then `Writing`, then
  `Completed` for a strict import into a batch destination; written and
  rejected rows after each batch of a partial import; `Reading` then `Writing`
  for a table read into memory before the target; `BytesRead` and `TotalBytes`
  of a seekable CSV stream, `BytesRead` without `TotalBytes` of a forward-only
  stream, and only `TotalBytes` for Excel; only `Completed` for a failing
  configuration; no report from a later call without progress; the
  configuration error of a progress in the CSV import and Excel export
  defaults; the inner options winning in the common options; exports and a
  workbook export with sheet names and counters across sheets; workbook
  imports without targets and a strict workbook into one writer; and the
  callback that throws while reading, after a batch, after the last batch, on
  `Completed`, with a cancellation the call requested, and with one it did
  not.
- Performed 2026-12-11: `ProgressWriteTests` imports CSV into SQLite and
  checks the committed rows after each commit group of two, a row error of
  the database counted in the group report, and `Checking` followed by the
  single commit of a strict import.
- Performed 2026-12-11: deliberate violations (a callback exception not
  recorded, a failure kept by a target but not taken before the report, a
  progress taken from the format defaults, no report after an EF Core commit
  group) each turn at least one of these tests red.
- Performed 2026-12-11: `FormatImportBenchmarks` and `FormatExportBenchmarks`
  with `--job short` and no progress, run on the state before this decision
  and after it; the allocated bytes per operation did not grow for any
  profile. The table is under More Information.

## Pros and Cons of the Options

### IProgress of a public report struct in the call options

- Good, because `IProgress<T>` is known to every .NET user interface and works
  with `Progress<T>` and own synchronous implementations alike.
- Good, because a call without progress creates no reporter and the per-record
  cost is one null check.
- Bad, because the library calls the receiver on its own path, so a slow
  receiver slows the call.

### Events or a progress interface on the format instance

- Good, because an application could subscribe once for all calls.
- Bad, because the instance is shared and immutable: concurrent calls would
  report to the same subscribers and need a call identity to tell them apart.

### Progress entries in the log through the logger of the format

- Good, because nothing new is needed in the public API.
- Bad, because a user interface cannot read the log, and a log entry per
  thousand records would flood the logs of services
  ([D-027](D-027-logging-and-tracing.md)).

## More Information

The reporter is internal and exists only when the call set a progress. It adds
up the live read counters of every table of the call, so a second pass does not
count a record twice and a workbook counts across its sheets. A write target
reports after a commit group or a completed batch and does not end with an
exception there: a failure of the callback in that report is kept, thrown at the
next record, or taken by the run before it decides the status, so the target
first finishes its group. A failure while reading is thrown at once and ends
the run like a technical abort. After a failure the callback is not called
again. The `Completed` report follows the completion function of the target or
the export log; an exception there is added to `Errors` without changing the
status, like an error of a completion function. An `OperationCanceledException`
while the call's token is canceled is the cancellation of the call.

`BytesRead` is the read position of the prepared input relative to its start
and includes what the CSV reader buffered ahead; the second pass of a table
starts at 0 again. `TotalBytes` is the remaining length of a seekable or
buffered input. A strict workbook import that a later sheet abandons can lower
`RowsWritten` from one report to the next; the `Completed` report always has
the counters of the report. The contract for applications is described in the
[errors and reports guide](../guides/errors-and-reports.md#progress).

Allocated kilobytes per operation without progress, BenchmarkDotNet 0.15.8
ShortRun on .NET 10.0.16 (Arm64), measured 2026-12-11 on the state before this
decision and after it:

| Benchmark | Profile | Before (KB) | After (KB) | Delta (KB) |
| --- | --- | ---: | ---: | ---: |
| Import | csv-conversions-v1 | 32,349.54 | 32,351.43 | +1.89 |
| Import | csv-errors-v1 | 25,365.44 | 25,366.86 | +1.42 |
| Import | csv-large-v1 | 243,833.38 | 243,834.45 | +1.07 |
| Import | csv-medium-v1 | 25,310.82 | 25,311.24 | +0.42 |
| Import | csv-selection-v1 | 19,054.73 | 19,055.02 | +0.29 |
| Import | csv-small-v1 | 361.16 | 361.20 | +0.04 |
| Import | csv-texts-v1 | 29,394.14 | 29,393.00 | -1.14 |
| Import | csv-wide-v1 | 27,859.39 | 27,859.34 | -0.05 |
| Import | xlsm-medium-v1 | 88,798.70 | 88,798.13 | -0.57 |
| Import | xlsx-strict-medium-v1 | 88,803.34 | 88,803.14 | -0.20 |
| Import | xlsx-conversions-v1 | 147,856.95 | 147,866.65 | +9.70 |
| Import | xlsx-errors-v1 | 90,337.73 | 90,337.72 | -0.01 |
| Import | xlsx-large-v1 | 884,990.60 | 884,990.70 | +0.10 |
| Import | xlsx-medium-v1 | 88,721.77 | 88,722.42 | +0.65 |
| Import | xlsx-selection-v1 | 56,173.23 | 56,173.94 | +0.71 |
| Import | xlsx-small-v1 | 1,482.40 | 1,482.45 | +0.05 |
| Import | xlsx-texts-v1 | 92,214.41 | 92,214.48 | +0.07 |
| Import | xlsx-wide-v1 | 122,653.94 | 122,659.06 | +5.12 |
| Import | xlsx-workbook-v1 | 133,229.90 | 133,227.34 | -2.56 |
| Export | csv-conversions-v1 | 36,221.74 | 36,221.79 | +0.05 |
| Export | csv-errors-v1 | 32,264.40 | 32,264.14 | -0.26 |
| Export | csv-large-v1 | 195,589.13 | 195,589.17 | +0.04 |
| Export | csv-medium-v1 | 19,807.06 | 19,807.06 | +0.00 |
| Export | csv-selection-v1 | 19,802.31 | 19,802.36 | +0.05 |
| Export | csv-small-v1 | 470.88 | 470.97 | +0.09 |
| Export | csv-texts-v1 | 37,540.56 | 37,540.61 | +0.05 |
| Export | csv-wide-v1 | 33,165.28 | 33,165.33 | +0.05 |
| Export | xlsx-conversions-v1 | 232,706.23 | 232,706.28 | +0.05 |
| Export | xlsx-errors-v1 | 124,620.25 | 124,622.30 | +2.05 |
| Export | xlsx-large-v1 | 1,250,444.22 | 1,250,444.27 | +0.05 |
| Export | xlsx-medium-v1 | 125,444.21 | 125,444.26 | +0.05 |
| Export | xlsx-selection-v1 | 19,937.19 | 19,937.23 | +0.04 |
| Export | xlsx-small-v1 | 1,692.66 | 1,692.75 | +0.09 |
| Export | xlsx-texts-v1 | 143,177.20 | 143,177.24 | +0.04 |
| Export | xlsx-wide-v1 | 203,590.64 | 203,590.69 | +0.05 |
| Export | xlsx-workbook-v1 | 193,564.05 | 193,561.32 | -2.73 |

No delta grows with the number of rows: the profiles with 1,000,000 rows
differ by at most 1.07 KB, so no row allocates. The constant deltas of 0.04 to
0.09 KB per call are the new reference fields of objects a call creates
anyway, such as the run, the table outcome, and the settings; a call without
progress creates no object for it. The larger deltas of single Excel profiles,
up to 9.70 KB, do not scale with the rows and changed between two runs after
the change (for example `xlsx-large-v1` +10.26 KB and then +0.10 KB), which is
the run-to-run variance of reading the packages.

### Re-evaluation Triggers

- Applications need progress for a call without changing its options, for
  example through dependency injection.
- A profile shows that the per-record null check or the reports cost a
  measurable share of a run.
- Applications need byte positions for Excel input.

### Decision History

- 2026-12-11: Decision recorded with status implemented.

### Implementation References

- [TabularProgress.cs](../../src/Doka.Tabular/Progress/TabularProgress.cs), [TabularProgressPhase.cs](../../src/Doka.Tabular/Progress/TabularProgressPhase.cs), [ProgressReporter.cs](../../src/Doka.Tabular/Progress/ProgressReporter.cs), [IReadCounts.cs](../../src/Doka.Tabular/Progress/IReadCounts.cs)
- [TableReader.cs](../../src/Doka.Tabular/Import/TableReader.cs), [ImportRun.Writing.cs](../../src/Doka.Tabular/Import/ImportRun.Writing.cs), [ImportRun.Report.cs](../../src/Doka.Tabular/Import/ImportRun.Report.cs), [BatchSink.Write.cs](../../src/Doka.Tabular/Import/BatchSink.Write.cs), [WorkbookImportRun.Report.cs](../../src/Doka.Tabular/Excel/WorkbookImportRun.Report.cs), [ExportEngine.cs](../../src/Doka.Tabular/Export/ExportEngine.cs), [ExportRun.cs](../../src/Doka.Tabular/Export/ExportRun.cs), [WriteSession.Rows.cs](../../src/Doka.Tabular.EntityFrameworkCore/Writing/WriteSession.Rows.cs)
- [ProgressTests.cs](../../tests/Doka.Tabular.Tests/ProgressTests.cs), [ProgressTests.Failures.cs](../../tests/Doka.Tabular.Tests/ProgressTests.Failures.cs), [ProgressTests.Exports.cs](../../tests/Doka.Tabular.Tests/ProgressTests.Exports.cs), [ProgressTests.Workbooks.cs](../../tests/Doka.Tabular.Tests/ProgressTests.Workbooks.cs), [ProgressWriteTests.cs](../../tests/Doka.Tabular.EntityFrameworkCore.Tests/ProgressWriteTests.cs)
- [FormatImportBenchmarks.cs](../../benchmarks/Doka.Tabular.Benchmarks/FormatImportBenchmarks.cs), [FormatExportBenchmarks.cs](../../benchmarks/Doka.Tabular.Benchmarks/FormatExportBenchmarks.cs)

### Sources

- No external sources; repository evidence only.
