# Errors and reports

## Exceptions and reports

`.Build()` throws `TabularConfigurationException` for structural map errors, and
a null required argument throws `ArgumentNullException`. Everything else is
part of the report.

## Strategies

| `Strategy` | Behavior |
| --- | --- |
| `ImportStrategy.Strict` (default) | One error and no record is taken over |
| `ImportStrategy.Partial` | Every valid logical record is taken over |

A parser or technical abort keeps the rows checked before it in a partial
import (EF: the confirmed commit groups; a batch destination: the completed
batches, see [Custom destinations](custom-destinations.md)); with a source key
nothing is kept.

## The error object

| Property | Meaning |
| --- | --- |
| `Code` | Stable `TabularErrorCode`; translate and react by code |
| `Kind` | `Configuration`, `Data`, or `Technical` |
| `Message` | English text without source values |
| `Location` | `RowNumber`, `RecordNumber`, `ColumnIndex`, `ColumnKey`, `Header`, `ExpectedHeader`, `PropertyPath`, `SheetName` |
| `RelatedLocations` | Other occurrences, for example of a duplicate key |
| `SourceValue` | Source text, only for columns with `IncludeSourceValue()` |

`TabularErrorCodes.All` lists the 33 library codes. Own codes are created with
`TabularErrorCode.Create("...")`.

System.Text.Json writes `Code`, `ColumnKey`, `PropertyPath`, and `SheetName` as
strings, so errors can go to a frontend as they are, for example
`{"Code":"tabular.conversion.invalidFormat", ...}`. Reading them back applies
the rules of each type. Enums such as `Kind` follow the serializer options of
the application; without `JsonStringEnumConverter` they are numbers.

## Reports

| Property | Import | Export |
| --- | --- | --- |
| `Status` | Succeeded, CompletedWithErrors, Failed, Canceled | Succeeded, Failed, Canceled |
| `IsComplete` | All selected rows were checked | All sources were enumerated |
| Counters | `RowsRead`, `RowsImported`, `RowsRejected`, `RowsSkipped`, `RowsPendingCommit`, `RowsUncertain` | `RowsRead`, `RowsWritten` |
| `Errors`, `TotalErrorCount`, `OmittedErrorCount` | Limited by `MaxErrorDetails` | Same |
| `FatalError` | The error that ended the run | Same |
| Output | `Items`, `ItemLocations`, `Journal` | `PathOutput`, `StreamOutput`, `FileId` |
| `CsvDelimiter` | The delimiter a CSV import read the records with; `null` for Excel | - |

Cancellation through the token is the status `Canceled` without an error.

## Rejected records

`MaxErrorDetails` limits the error details, so a report can count more
rejected records than it describes. Set `IncludeRejectedRecordLocations` to
`true` in the CSV, Excel, workbook, or common import options to list every
record rejected because of its own data errors or by the write target in
`report.RejectedRecordLocations`, also when `MaxErrorDetails` is zero:

```csharp
var report = await csv.ImportAsync(
    stream,
    map,
    new CsvImportOptions { MaxErrorDetails = 0, IncludeRejectedRecordLocations = true },
    cancellationToken);
var lines = report.RejectedRecordLocations.Select(record => record.RowNumber);
```

- `RecordNumber` counts the data records from one, without the header.
- `RowNumber` is the line where a CSV record starts and the worksheet row of
  an Excel record.
- The entries hold coordinates only, no values.
- Duplicate detection rejects records after the table is read, so the list
  is not in source order; sort by `RecordNumber` where the order matters.
- Rows that the write target rejects, an EF Core target with a row error or
  the writer of a batch destination, are listed after the records rejected
  while reading the table; the `FatalError` that ended a run is not listed.
- In a workbook import, each sheet result from `report.Get(sheet)` lists the
  records of its sheet.

The default leaves the list empty; when enabled, it needs memory in
proportion to the number of rejected records.

## Item locations

`Items` holds the returned records without their position in the file. Set
`IncludeItemLocations` to `true` in the CSV, Excel, workbook, or common import
options to list every item of `report.Items` with the coordinates of its record
in `report.ItemLocations`, for example to point a later check of the
application back to the line of the file:

```csharp
var report = await csv.ImportAsync(
    stream,
    map,
    new CsvImportOptions { Strategy = ImportStrategy.Partial, IncludeItemLocations = true },
    cancellationToken);
foreach (var location in report.ItemLocations!)
{
    Check(location.Item, location.RowNumber);
}
```

- Each entry carries the item itself, the same instance as at the same position
  in `Items`, unlike `RejectedRecordLocations`, which holds coordinates only.
- `RecordNumber` and `RowNumber` count like those of rejected records: the
  data record from one without the header, and the line where a CSV record
  starts or the worksheet row of an Excel record.
- The list follows `Items`: a strict import that fails releases neither; with
  a source key it holds the records the duplicate check kept; with an EF Core
  target it needs `ReturnItems` and lists the committed items; a batch
  destination, which returns no items, has no list either, and its writer
  receives the coordinates with each record through
  [`ForLocated`](custom-destinations.md#write-batches-with-source-coordinates).
- In a workbook import, each sheet result from `report.Get(sheet)` lists the
  items of its sheet.

Without the option `ItemLocations` is `null`. With it, the report holds one
more entry per returned item.

## Progress

Set `Progress` in the import or export options of a call to receive
`TabularProgress` reports, for example for a progress bar:

```csharp
var report = await csv.ImportAsync(
    stream,
    map,
    destination,
    new CsvImportOptions { Progress = new Progress<TabularProgress>(Show) },
    cancellationToken);
```

| Property | Meaning |
| --- | --- |
| `Phase` | `Reading` without a target or before an in-memory write, `Checking` in the first pass of a table that is read twice, `Writing` while a target or the export receives rows, `Completed` once at the end |
| `RowsRead` | Data records read so far, counted once also when a table is read twice; for an export, records read from the source |
| `RowsRejected` | Records rejected so far, while reading or by the write target |
| `RowsWritten` | Rows the write targets count as imported, or rows an export wrote; an import without target counts its items only in `Completed` |
| `BytesRead` | Bytes a CSV import read in the current pass, including the reader's buffer; `null` for Excel and exports |
| `TotalBytes` | Length of a seekable or buffered input; `null` otherwise and for exports |
| `SheetName` | The sheet of a multi-sheet import or export; `null` for single tables and in `Completed` |

A call reports at every phase or sheet change, after every
`TabularProgress.RowInterval` (1000) records of a pass, after each commit group
of an EF Core target and each completed batch of a batch destination, and
exactly once with `Completed`, whose counters equal those of the report. The
counters cover the whole workbook. A commit group or batch of one row reports
after every row; choose larger groups for fewer reports.

The call invokes `Report` directly between two of its steps, so a slow
`Report` slows the call. `Progress<T>` hands each report to the
synchronization context captured when it was created, or to the thread pool;
its handler then runs after `Report` returned, so its exceptions do not reach
the call, and without a context the reports can arrive out of order. Implement
`IProgress<TabularProgress>` directly to receive each report at once. A call
without `Progress` creates nothing for it.

`Progress` belongs to the call only: set in `CsvFormatOptions.Import` or
`.Export`, `ExcelFormatOptions.Import` or `.Export`, it is a configuration
error of every call of that instance. In `TabularImportOptions` and
`TabularExportOptions` the value of the inner `Csv` or `Excel` options wins.

An exception of the callback is treated like an exception of other
application functions: it ends the call with `FatalError` code
`tabular.callback.failed`, the status `Failed`, and the rows a target confirmed
before stay; the callback is not called again, also not for `Completed`. A
report after a commit or batch keeps the failure until the next record, so the
target first finishes its group. An exception of the `Completed` report is
added to `Errors` without changing the status, like an error of a completion
function. An `OperationCanceledException` while the call's token is canceled is
the cancellation of the call.
