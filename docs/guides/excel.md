# Excel

## Formats

Imports read XLSX Transitional, XLSX Strict, and XLSM; macros are never run.
XLS, XLSB, and encrypted workbooks are `tabular.schema.unsupportedFormat`.
`ExpectedVariant` restricts an import to `ExcelVariant.Xlsx` or
`ExcelVariant.Xlsm`. Exports write XLSX Transitional.

## Reading

- `SheetName` chooses a sheet; without it, a workbook with one sheet is read
  and several sheets are `tabular.schema.ambiguousSheet`.
- `StartRow` and `EndRow` select the table; `RowNumber` is always the sheet row.
- `VisibleRowsOnly` skips rows hidden by Excel.
- Cell values outside the selection are not read, so they cause no error; the
  XML of the whole sheet is still checked.
- Rows with only formatting are skipped. Stored formula results are read like
  values; a missing result or an error value is a field error, and
  `RejectFormulas()` rejects every formula in a column.
- A text field reads a number cell as its number text and a Boolean cell as
  `TRUE` or `FALSE`; see [Maps and values](maps-and-values.md#conversion).

`IncludeRejectedRecordLocations` in the Excel and workbook import options lists
the worksheet row of every rejected record; see
[Errors and reports](errors-and-reports.md#rejected-records).
`IncludeItemLocations` lists the worksheet row of every returned item; see
[item locations](errors-and-reports.md#item-locations).

## Writing

Numbers, dates, and times are native cells with the number format of the map.
Text stays text, also when it looks like a number or formula.

```csharp
var options = new ExcelExportOptions
{
    SheetName = TabularSheetName.Create("Contacts"),
    WriteHeader = true,
    Layout = new ExcelLayoutOptions
    {
        Mode = ExcelLayoutMode.Table,
        HeaderFill = ExcelColor.Create("#3A5A8C"),
        HeaderFontColor = ExcelColor.Create("#FFFFFF"),
        HeaderBold = true,
        Columns = new Dictionary<ColumnKey, ExcelColumnLayout> { [ColumnKey.Create("email")] = new() { Width = 30 } }
    }
};
```

Table mode needs a header, contiguous columns, and unique headers. Filter and
frozen header default to `Auto`: present when there is a header and at least
one data row. Excel limits (1,048,576 rows, 16,384 columns, 32,767 characters
per cell) are `tabular.schema.limitExceeded`. Target paths ending in `.xls`,
`.xlsm`, or `.xlsb` are rejected.

## Table styles

In table mode (`ExcelLayoutMode.Table`) the sheet gets an Excel table object
with a built-in table style:

- `TableStyle` chooses the style: `ExcelTableStyle.Light1` to `Light21`,
  `Medium1` to `Medium28`, `Dark1` to `Dark11`, or `None` for a table object
  without style. The default is `Medium2`.
- `BandedRows` shades every second row; it is on by default.
- `TableName` names the table; without it the tables are `TabularExport`,
  `TabularExport_2`, and so on.

`TableName`, `TableStyle`, and `BandedRows` are allowed in table mode only.
The header settings `HeaderFill`, `HeaderFontColor`, `HeaderBold`,
`HeaderVerticalAlignment`, and `HeaderHeight` apply in both modes. They are
cell formats of the header row, so in table mode they take precedence over the
header of the table style, and the style still shades the data rows.

### Report theme

The workbooks of the report template use a dark blue header with bold white
text on `Medium2` with banded rows, a frozen header with a filter, and fixed
column widths:

```csharp
var layout = new ExcelLayoutOptions
{
    Mode = ExcelLayoutMode.Table,
    TableStyle = ExcelTableStyle.Medium2,
    BandedRows = true,
    HeaderFill = ExcelColor.Create("#3A5A8C"),
    HeaderFontColor = ExcelColor.Create("#FFFFFF"),
    HeaderBold = true,
    HeaderVerticalAlignment = ExcelVerticalAlignment.Center,
    HeaderHeight = 22,
    Columns = new Dictionary<ColumnKey, ExcelColumnLayout>
    {
        [ColumnKey.Create("month")] = new() { Width = 14 },
        [ColumnKey.Create("balance")] = new() { Width = 18 }
    }
};
```

Filter and frozen header need no setting: both default to `Auto` and are
present with a header and at least one data row. The number formats of the
template belong to the map, for example `ExcelNumberFormat("#,##0.00 [$EUR];[Red]-#,##0.00 [$EUR]")`
for amounts, `ExcelNumberFormat("dd.mm.yyyy")` for dates, and
`ExcelNumberFormat("mmmm yyyy")` for months; see
[Maps and values](maps-and-values.md). As `Layout` of
`ExcelWorkbookExportOptions`, the theme applies to every sheet of a workbook
without its own layout; a sheet layout replaces it completely.

## Several sheets

```csharp
var workbook = ExcelExport.Create()
    .Add(TabularSheetName.Create("Customers"), customers, customerMap, new ExcelSheetExportOptions { WriteHeader = true })
    .Add(TabularSheetName.Create("Orders"), orders, orderMap)
    .Build();
var result = await excel.ExportAsync(workbook, path, cancellationToken);

var definition = ExcelImport.Create();
var customerSheet = definition.Add(TabularSheetName.Create("Customers"), customerMap);
var orderSheet = definition.Add(TabularSheetName.Create("Orders"), orderMap, orderTarget);
var report = await excel.ImportAsync(stream, definition.Build(), cancellationToken);
var customers = report.Get(customerSheet).Items;
```

A strict import covers all sheets; `TabularWriteOptions.TransactionPerSheet`
gives each sheet its own transaction. Sheets with a target are written while
they are read: a strict import checks every sheet of its transaction before the
first write and then reads them a second time, see
[memory of imports into a target](resources-and-limits.md#memory-of-imports-into-a-target).
