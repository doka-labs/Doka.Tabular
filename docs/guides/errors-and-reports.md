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
import (EF: the confirmed commit groups); with a source key nothing is kept.

## The error object

| Property | Meaning |
| --- | --- |
| `Code` | Stable `TabularErrorCode`; translate and react by code |
| `Kind` | `Configuration`, `Data`, or `Technical` |
| `Message` | English text without source values |
| `Location` | `RowNumber`, `RecordNumber`, `ColumnIndex`, `ColumnKey`, `Header`, `ExpectedHeader`, `PropertyPath`, `SheetName` |
| `RelatedLocations` | Other occurrences, for example of a duplicate key |
| `SourceValue` | Source text, only for columns with `IncludeSourceValue()` |

`TabularErrorCodes.All` lists the 32 library codes. Own codes are created with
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
| Output | `Items`, `Journal` | `PathOutput`, `StreamOutput`, `FileId` |

Cancellation through the token is the status `Canceled` without an error.

## Rejected records

`MaxErrorDetails` limits the error details, so a report can count more
rejected records than it describes. Set `IncludeRejectedRecordLocations` to
`true` in the CSV, Excel, workbook, or common import options to list every
record rejected because of its own data errors in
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
- Rejections by the write target and the `FatalError` that ended a run are not
  listed.
- In a workbook import, each sheet result from `report.Get(sheet)` lists the
  records of its sheet.

The default leaves the list empty; when enabled, it needs memory in
proportion to the number of rejected records.
