# Doka.Tabular

Typed CSV and Excel import and export for .NET, without third-party libraries.
One immutable map per record type drives import and export in both formats,
and every call returns a report with stable error codes instead of throwing.
For applications that exchange records with people or other systems through
files.

## Features

- Describe the columns of a record type once in an immutable map and use it
  for import and export in CSV and Excel.
- Read and write CSV after RFC 4180 with a chosen delimiter, encoding, header
  mode and line-break rules; imports can detect the delimiter from candidates,
  and CSV exports can be protected against formula injection with a quote
  prefix that the import removes again.
- Read XLSX Transitional, XLSX Strict and XLSM workbooks and write XLSX, with
  sheet selection, row ranges and a table layout with a styled header.
- Import and export workbooks with several sheets in one call.
- Validate values, mark columns as required, translate headers and values, and
  convert numbers, dates, times, enums, flags and own types in both
  directions.
- Import strictly or partially and read the status, the counters and a stable
  error code with its location for every rejected record from the report.
- Write imported records in batches into an own store through a function or a
  writer that completes, abandons, or rejects single rows.
- Import from and export to streams, paths or a buffered file, with limits for
  memory, temporary files and input size.
- Follow every call in logs and traces through `ILogger` and an
  `ActivitySource`, without source values in the events.
- Register both formats and the common entry points as singletons in a
  dependency container with `AddTabular()`; the formats take the logger
  factory and the clock of the container.

## Compatibility

| Package | .NET |
| --- | --- |
| `1.x` | 10 (`net10.0`), 11 (`net11.0`) |

## Installation

The package targets `net10.0` and `net11.0`. On .NET 10 it depends only on
`Microsoft.Extensions.DependencyInjection.Abstractions` and
`Microsoft.Extensions.Logging.Abstractions`, which NuGet installs with it; .NET
11 contains both in its shared framework, so there the package has no
dependency.

```sh
dotnet add package Doka.Tabular
```

## Getting started

The example imports the valid records of a CSV stream, prints the error code of
each rejected record and exports the valid records to an XLSX workbook.

```csharp
var map = TabularMap.For<Article>()
    .Column(x => x.Number, index: 0)
    .Column(x => x.Stock, index: 1, configure: c => c.Validate(stock => stock >= 0))
    .Build();

var csv = new CsvFormat(new CsvFormatOptions());
var report = await csv.ImportAsync(source, map,
    new CsvImportOptions { Strategy = ImportStrategy.Partial }, cancellationToken);

foreach (var error in report.Errors)
{
    Console.WriteLine($"{error.Code} in record {error.Location.RecordNumber}");
}

var excel = new ExcelFormat(new ExcelFormatOptions());
await excel.ExportAsync(report.Items!, map, target, cancellationToken);
```

## Examples

### Import a sheet with a header row

The example reads the sheet `Contacts` of a workbook and finds the columns by
their headers.

```csharp
var map = TabularMap.For<Contact>()
    .Column(x => x.Number, index: 0, configure: c => c.Header("Number"))
    .Column(x => x.Email, index: 1, configure: c => c.Header("Email").Required())
    .Build();

var excel = new ExcelFormat(new ExcelFormatOptions());
var report = await excel.ImportAsync("contacts.xlsx", map,
    new ExcelImportOptions
    {
        SheetName = TabularSheetName.Create("Contacts"),
        Binding = ColumnBinding.ByHeaderName
    },
    cancellationToken);
```

### Export and import a workbook with several sheets

The example writes customers and orders into one workbook and reads both
sheets back with one call.

```csharp
var workbook = ExcelExport.Create()
    .Add(TabularSheetName.Create("Customers"), customers, customerMap,
        new ExcelSheetExportOptions { WriteHeader = true })
    .Add(TabularSheetName.Create("Orders"), orders, orderMap)
    .Build();
await excel.ExportAsync(workbook, path, cancellationToken);

var definition = ExcelImport.Create();
var customerSheet = definition.Add(TabularSheetName.Create("Customers"), customerMap);
var orderSheet = definition.Add(TabularSheetName.Create("Orders"), orderMap);
var report = await excel.ImportAsync(path, definition.Build(), cancellationToken);
var importedOrders = report.Get(orderSheet).Items;
```

### Choose the format per call

The example imports an upload in the format the caller names and returns a
CSV file that is handed out only on full success.

```csharp
var import = new TabularImport(csv, excel);
var export = new TabularExport(csv, excel);

var report = await import.ImportAsync(upload, TabularType.Excel, map,
    new TabularImportOptions { Binding = ColumnBinding.ByHeaderName }, cancellationToken);

var (exportReport, file) = await export.ExportAsync(contacts, map, TabularType.Csv,
    new TabularExportOptions { WriteHeader = true }, cancellationToken);
```

### List every rejected record

The example keeps the report free of error details and still lists the line
of every record that was rejected because of its own data.

```csharp
var report = await csv.ImportAsync(stream, map,
    new CsvImportOptions
    {
        Strategy = ImportStrategy.Partial,
        MaxErrorDetails = 0,
        IncludeRejectedRecordLocations = true
    },
    cancellationToken);
var lines = report.RejectedRecordLocations.Select(record => record.RowNumber);
```

### Keep the line of every returned record

The example returns each valid record with the line it starts on, so that a
later check of the application can name the line of the file.

```csharp
var report = await csv.ImportAsync(stream, map,
    new CsvImportOptions { Strategy = ImportStrategy.Partial, IncludeItemLocations = true },
    cancellationToken);
var lines = report.ItemLocations!.Select(location => (location.Item, location.RowNumber));
```

## Related packages

| Package | Purpose |
| --- | --- |
| [Doka.Tabular.EntityFrameworkCore](https://www.nuget.org/packages/Doka.Tabular.EntityFrameworkCore) | Writes imported records into EF Core entities with insert, upsert and lookup targets and records imports and exports in journals. |

## Documentation

- [Repository README](https://github.com/doka-labs/Doka.Tabular/blob/main/README.md)
- [Getting started](https://github.com/doka-labs/Doka.Tabular/blob/main/docs/guides/getting-started.md)
- [Maps and values](https://github.com/doka-labs/Doka.Tabular/blob/main/docs/guides/maps-and-values.md)
- [CSV](https://github.com/doka-labs/Doka.Tabular/blob/main/docs/guides/csv.md)
- [Excel](https://github.com/doka-labs/Doka.Tabular/blob/main/docs/guides/excel.md)
- [Errors and reports](https://github.com/doka-labs/Doka.Tabular/blob/main/docs/guides/errors-and-reports.md)
- [Custom destinations](https://github.com/doka-labs/Doka.Tabular/blob/main/docs/guides/custom-destinations.md)
- [API reference](https://doka-labs.github.io/Doka.Tabular/)

## Feedback and support

Report problems and ideas in the
[issues](https://github.com/doka-labs/Doka.Tabular/issues); the
[support policy](https://github.com/doka-labs/Doka.Tabular/blob/main/SUPPORT.md)
describes the channels and what is maintained.

## License

The package is licensed under `MIT`; see
[LICENSE](https://github.com/doka-labs/Doka.Tabular/blob/main/LICENSE).
