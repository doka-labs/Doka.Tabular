using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Excel.Tests;

public sealed partial class ExcelConfigurationTests
{
    [Fact]
    public async Task ExportAsync_WorkbookWithoutSheets_IsAConfigurationErrorBeforeWriting()
    {
        // Arrange
        var target = new MemoryStream();

        // Act
        var report = await ExcelInstance.Format.ExportAsync(
            ExcelExport
                .Create()
                .Build(),
            target,
            Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, "A multi-sheet export needs at least one sheet."),
            (report.Status, Assert.Single(report.Errors)
                .Message));

        Assert.Equal(0, target.Length);
    }

    [Fact]
    public async Task ExportAsync_WorkbookSheetFromAnAsynchronousQuery_IsExported()
    {
        // Arrange
        var workbook = ExcelExport
            .Create()
            .Add(TabularSheetName.Create("Kunden"), new AsyncQuery<Customer>(s_rows), s_customers)
            .Build();

        // Act
        var (report, file) = await ExcelInstance.ExportAsync(workbook, Token);

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 2L), (report.Status, report.RowsWritten));
        Assert.Equal([["1", "Ada"], ["2", "Bob"]], Cells(TabularType.Excel, file!, "Kunden"));
    }

    [Fact]
    public async Task ExportAsync_WorkbookSheetFromASynchronousQuery_IsAConfigurationErrorOfTheSheet()
    {
        // Arrange
        var workbook = ExcelExport
            .Create()
            .Add(TabularSheetName.Create("Kunden"), s_rows, s_customers)
            .Add(TabularSheetName.Create("Abfrage"), s_rows.AsQueryable(), s_customers)
            .Build();

        var target = new MemoryStream();

        // Act
        var report = await ExcelInstance.Format.ExportAsync(workbook, target, Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Configuration.Invalid,
                "The query does not support asynchronous enumeration; it would be read synchronously.", "Abfrage"),
            (report.Status, error.Code, error.Message, error.Location.SheetName?.Value));

        Assert.Equal(0, target.Length);
    }

    [Theory]
    [InlineData("Daten")]
    [InlineData("DATEN")]
    public async Task ExportAsync_ExplicitTableNameUsedTwice_IsAConfigurationErrorOfTheSecondSheet(
        string second
    )
    {
        // Arrange
        var workbook = ExcelExport
            .Create()
            .Add(TabularSheetName.Create("Eins"), s_rows, s_customers, TableSheet(ExcelTableName.Create("Daten")))
            .Add(TabularSheetName.Create("Zwei"), s_rows, s_customers, TableSheet(ExcelTableName.Create(second)))
            .Build();

        var target = new MemoryStream();

        // Act
        var report = await ExcelInstance.Format.ExportAsync(workbook, target, Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(
            (ReportStatus.Failed, $"The table name {second} is used more than once in the workbook.", "Zwei"),
            (report.Status, error.Message, error.Location.SheetName?.Value));

        Assert.Equal(0, target.Length);
    }

    [Fact]
    public async Task ExportAsync_ExplicitTableNameEqualToTheFirstAutomaticName_MovesTheAutomaticNameOn()
    {
        // Arrange
        var workbook = ExcelExport
            .Create()
            .Add(
                TabularSheetName.Create("Eins"),
                s_rows,
                s_customers,
                TableSheet(ExcelTableName.Create("tabularexport")))
            .Add(TabularSheetName.Create("Zwei"), s_rows, s_customers, TableSheet(null))
            .Build();

        // Act
        var (report, file) = await ExcelInstance.ExportAsync(workbook, Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(["tabularexport", "TabularExport_2"], TableNames(file!));
    }

    [Fact]
    public async Task ExportAsync_WorkbookSheetWithoutOwnLayout_TakesTheLayoutOfTheFormatDefaults()
    {
        // Arrange
        var format = new CheckedExcelFormat(
            new ExcelFormat(
                new ExcelFormatOptions
                {
                    Export = new ExcelExportOptions { Layout = new ExcelLayoutOptions { StartRow = 3 } },
                }));

        var workbook = ExcelExport
            .Create()
            .Add(
                TabularSheetName.Create("Eigene"),
                s_rows,
                s_customers,
                new ExcelSheetExportOptions { Layout = new ExcelLayoutOptions { StartRow = 2 } })
            .Add(TabularSheetName.Create("Vorgabe"), s_rows, s_customers)
            .Build();

        // Act
        var (report, file) = await format.ExportAsync(workbook, Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([2U, 3U], FirstRows(file!));
    }

    [Fact]
    public async Task ImportAsync_WorkbookWithoutSheets_IsAConfigurationError()
    {
        // Arrange
        var file = Workbook(("Kunden", [[1, "Ada"]]));

        // Act
        var report = await ExcelInstance.ImportAsync(
            file,
            ExcelImport
                .Create()
                .Build(),
            Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Configuration.Invalid,
                "A multi-sheet import needs at least one sheet."),
            (report.Status, Assert.Single(report.Errors)
                .Code, report.Errors[0].Message));
    }

    [Fact]
    public async Task ImportAsync_SheetConfiguredTwice_IsAConfigurationErrorAndReadsNoSheet()
    {
        // Arrange
        var file = Workbook(("Kunden", [[1, "Ada"]]));
        var definition = ExcelImport.Create();
        var first = definition.Add(TabularSheetName.Create("Kunden"), s_customers);
        definition.Add(TabularSheetName.Create("Kunden"), s_customers);

        // Act
        var report = await ExcelInstance.ImportAsync(file, definition.Build(), Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, "A sheet is configured more than once."),
            (report.Status, Assert.Single(report.Errors)
                .Message));

        Assert.Empty(
            report.Get(first)
                .Items
            ?? []);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(3, 2)]
    [InlineData(null, 1_048_577)]
    [InlineData(1_048_577, null)]
    public async Task ImportAsync_WorkbookSheetReadRangeOutsideTheSheet_IsAConfigurationErrorOfTheSheet(
        int? startRow,
        int? endRow
    )
    {
        // Arrange
        var file = Workbook(("Kunden", [[1, "Ada"]]));
        var definition = ExcelImport.Create();
        definition.Add(
            TabularSheetName.Create("Kunden"),
            s_customers,
            new ExcelSheetImportOptions
            {
                StartRow = startRow,
                EndRow = endRow,
            });

        // Act
        var report = await ExcelInstance.ImportAsync(file, definition.Build(), Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Configuration.Invalid,
                "StartRow and EndRow must lie within the sheet.", "Kunden"),
            (report.Status, error.Code, error.Message, error.Location.SheetName?.Value));
    }

    [Fact]
    public async Task ImportAsync_WorkbookSheetReadRangeToTheLastSheetRow_IsAccepted()
    {
        // Arrange
        var file = Workbook(("Kunden", [[1, "Ada"], [2, "Bob"]]));
        var definition = ExcelImport.Create();
        var sheet = definition.Add(
            TabularSheetName.Create("Kunden"),
            s_customers,
            new ExcelSheetImportOptions
            {
                StartRow = 1,
                EndRow = 1_048_576,
            });

        // Act
        var report = await ExcelInstance.ImportAsync(file, definition.Build(), Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(
            s_rows,
            report.Get(sheet)
                .Items);
    }

    [Fact]
    public async Task ImportAsync_WorkbookSheetStartRowOnTheLastSheetRow_ReadsThatRow()
    {
        // Arrange
        var workbook = RawWorkbook.Create(LastSheetRow);
        var definition = ExcelImport.Create();
        var sheet = definition.Add(
            TabularSheetName.Create("Sheet1"),
            s_customers,
            new ExcelSheetImportOptions { StartRow = 1_048_576 });

        // Act
        var report = await ExcelInstance.ImportAsync(workbook, definition.Build(), Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(
            [new Customer(7, "Zoe")],
            report.Get(sheet)
                .Items);
    }

    [Fact]
    public async Task ImportAsync_WorkbookSheetWithoutOwnOptions_TakesTheDefaultsOfTheFormat()
    {
        // Arrange
        var format = new ExcelFormat(
            new ExcelFormatOptions
            {
                Import = new ExcelImportOptions
                {
                    Binding = ColumnBinding.ByIndexWithHeader,
                    TrimFields = true,
                },
            });

        var file = Workbook(("Kunden", [["Id", "Name"], [1, "  Ada  "]]));
        var definition = ExcelImport.Create();
        var customers = definition.Add(TabularSheetName.Create("Kunden"), s_customers);

        // Act
        var report = await format.ImportAsync(file, definition.Build(), Token);

        // Assert
        Assert.Equal(
            [new Customer(1, "Ada")],
            report.Get(customers)
                .Items);
    }

    [Fact]
    public async Task ImportAsync_WorkbookSheetWithARowMap_ReturnsTheRecordsOfEveryRole()
    {
        // Arrange
        var file = Workbook(("Kunden", [[1, "Ada"]]));
        var rows = RowMap.Create();
        var customer = rows.Add(s_customers);
        var number = rows.Add(s_numbers);
        var definition = ExcelImport.Create();
        var sheet = definition.Add(TabularSheetName.Create("Kunden"), rows.Build());

        // Act
        var report = await ExcelInstance.ImportAsync(file, definition.Build(), Token);

        // Assert
        var row = Assert.Single(
            report.Get(sheet)
                .Items!);

        Assert.Equal((new Customer(1, "Ada"), new Numbered(1)), (row.Get(customer), row.Get(number)));
    }

    [Fact]
    public async Task Get_HandleWithAnOrdinalBeyondTheSheetsOfTheReport_IsRejected()
    {
        // Arrange
        var file = Workbook(("Kunden", [[1, "Ada"]]));
        var definition = ExcelImport.Create();
        definition.Add(TabularSheetName.Create("Kunden"), s_customers);
        var other = ExcelImport.Create();
        other.Add(TabularSheetName.Create("Kunden"), s_customers);
        var beyond = other.Add(TabularSheetName.Create("Andere"), s_customers);
        var report = await ExcelInstance.ImportAsync(file, definition.Build(), Token);

        // Act
        var exception = Record.Exception(() => report.Get(beyond));

        // Assert
        Assert.Equal(
            "sheet",
            Assert.IsType<ArgumentException>(exception)
                .ParamName);
    }

    private static ExcelSheetExportOptions TableSheet(
        ExcelTableName? name
    ) => new()
    {
        WriteHeader = true,
        Layout = new ExcelLayoutOptions
        {
            Mode = ExcelLayoutMode.Table,
            TableName = name,
        },
    };

    private static List<string> TableNames(
        Stream file
    )
    {
        using var document = OpenWorkbook(file);
        var workbook = document.WorkbookPart!;

        return
        [
            .. workbook.Workbook!.Sheets!
                .Elements<Sheet>()
                .Select(sheet => (WorksheetPart)workbook.GetPartById(sheet.Id!))
                .SelectMany(part => part.TableDefinitionParts)
                .Select(part => part.Table!.Name!.Value!),
        ];
    }

    private static List<uint> FirstRows(
        Stream file
    )
    {
        using var document = OpenWorkbook(file);
        var workbook = document.WorkbookPart!;

        return
        [
            .. workbook.Workbook!.Sheets!
                .Elements<Sheet>()
                .Select(sheet => (WorksheetPart)workbook.GetPartById(sheet.Id!))
                .Select(part => part.Worksheet!.GetFirstChild<SheetData>()!
                    .Elements<Row>()
                    .First()
                    .RowIndex!.Value),
        ];
    }
}
