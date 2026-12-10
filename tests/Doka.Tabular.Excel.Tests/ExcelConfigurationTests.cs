using DocumentFormat.OpenXml.Spreadsheet;
using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Excel.Tests;

/// <summary>
/// Configuration checked before any byte is read or written: read range, start cell, table headers, synchronous
/// queries, and defaults of the format instance that fill unset call options.
/// </summary>
public sealed partial class ExcelConfigurationTests
{
    private const string RangeProblem =
        "StartRow and EndRow must lie within the sheet and EndRow must not precede StartRow.";

    private const string LastSheetRow =
        """<row r="1048576"><c r="A1048576"><v>7</v></c><c r="B1048576" t="inlineStr"><is><t>Zoe</t></is></c></row>""";

    private static readonly TabularMap<Customer> s_customers = TabularMap
        .For<Customer>()
        .Column(x => x.Id, index: 0, configure: c => c.Header("Id"))
        .Column(x => x.Name, index: 1, configure: c => c.Header("Name"))
        .Build();

    private static readonly TabularMap<Numbered> s_numbers = TabularMap
        .For<Numbered>()
        .Column(x => x.Id, index: 0, key: ColumnKey.Create("number"))
        .Build();

    private static readonly Customer[] s_rows = [new(1, "Ada"), new(2, "Bob")];

    public static TheoryData<int?, int?> RangesOutsideTheSheet => new()
    {
        { 0, null },
        { -1, 5 },
        { 3, 2 },
        { null, 1_048_577 },
        { 1_048_577, null },
    };

    [Theory]
    [MemberData(nameof(RangesOutsideTheSheet))]
    public async Task ImportAsync_ReadRangeOutsideTheSheet_IsAConfigurationErrorBeforeReading(
        int? startRow,
        int? endRow
    )
    {
        // Arrange
        // WHY: The input is no workbook; a read would report a format mismatch instead of the range.
        var input = TestInput.Utf8("not a workbook");

        // Act
        var report = await ExcelInstance.ImportAsync(
            input,
            s_customers,
            new ExcelImportOptions
            {
                StartRow = startRow,
                EndRow = endRow,
            },
            Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Configuration.Invalid, RangeProblem),
            (report.Status, error.Code, error.Message));
    }

    [Theory]
    [InlineData(1, 1_048_576)]
    [InlineData(2, 2)]
    public async Task ImportAsync_ReadRangeAtTheSheetLimits_IsAccepted(
        int startRow,
        int endRow
    )
    {
        // Arrange
        var file = Workbook(("Sheet1", [[1, "Ada"], [2, "Bob"]]));

        // Act
        var report = await ExcelInstance.ImportAsync(
            file,
            s_customers,
            new ExcelImportOptions
            {
                StartRow = startRow,
                EndRow = endRow,
            },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(s_rows.Where(row => row.Id >= startRow && row.Id <= endRow), report.Items);
    }

    [Fact]
    public async Task ImportAsync_StartRowOnTheLastSheetRow_ReadsThatRow()
    {
        // Arrange
        var workbook = RawWorkbook.Create(LastSheetRow);

        // Act
        var report = await ExcelInstance.ImportAsync(
            workbook,
            s_customers,
            new ExcelImportOptions { StartRow = 1_048_576 },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Customer(7, "Zoe")], report.Items);
    }

    [Fact]
    public async Task ImportAsync_UnsetCallOptions_TakeTheDefaultsOfTheFormat()
    {
        // Arrange
        var format = new ExcelFormat(
            new ExcelFormatOptions
            {
                Import = new ExcelImportOptions
                {
                    SheetName = TabularSheetName.Create("Second"),
                    StartRow = 2,
                    EndRow = 3,
                    VisibleRowsOnly = true,
                },
            });

        var parts = RawPackage.Standard("""<row r="1"><c r="A1"><v>9</v></c></row>""");
        parts["xl/workbook.xml"] = RawPackage.WorkbookPart(
            """<sheet name="First" sheetId="1" r:id="rId1"/><sheet name="Second" sheetId="2" r:id="rId2"/>""");

        parts["xl/_rels/workbook.xml.rels"] = RawPackage.RelationshipsPart(
            ("rId1", "worksheet", "worksheets/sheet1.xml"),
            ("rId2", "worksheet", "worksheets/sheet2.xml"));

        parts["xl/worksheets/sheet2.xml"] = RawPackage.SheetPart(
            """
            <row r="1"><c r="A1"><v>1</v></c></row>
            <row r="2"><c r="A2"><v>2</v></c></row>
            <row r="3" hidden="1"><c r="A3" t="inlineStr"><is><t>x</t></is></c></row>
            <row r="4"><c r="A4" t="inlineStr"><is><t>y</t></is></c></row>
            """);

        // Act
        // WHY: The call sets another option, so its unset ones are merged with the defaults one by one.
        var report = await format.ImportAsync(
            RawWorkbook.Zip(parts),
            s_numbers,
            new ExcelImportOptions { TrimFields = true },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Numbered(2)], report.Items);
    }

    [Fact]
    public async Task ImportAsync_ExpectedVariantOfTheFormatDefaults_RejectsAnotherVariant()
    {
        // Arrange
        var format = new ExcelFormat(
            new ExcelFormatOptions { Import = new ExcelImportOptions { ExpectedVariant = ExcelVariant.Xlsm } });

        var file = RawWorkbook.Create("""<row r="1"><c r="A1"><v>1</v></c></row>""");

        // Act
        var report = await format.ImportAsync(file, s_numbers, new ExcelImportOptions { TrimFields = true }, Token);

        // Assert
        Assert.Equal(
            (TabularErrorCodes.Schema.FormatMismatch, "The workbook is Xlsx, but Xlsm was expected."),
            (Assert.Single(report.Errors)
                .Code, report.Errors[0].Message));

        Assert.Empty(report.Items!);
    }

    [Fact]
    public async Task ExportAsync_UnsetCallOptions_TakeTheDefaultsOfTheFormat()
    {
        // Arrange
        var format = new ExcelFormat(
            new ExcelFormatOptions
            {
                Export = new ExcelExportOptions
                {
                    WriteHeader = true,
                    SheetName = TabularSheetName.Create("Kunden"),
                    Layout = new ExcelLayoutOptions { StartRow = 2 },
                },
            });

        var target = new MemoryStream();

        // Act
        // WHY: The call sets another option, so its unset ones are merged with the defaults one by one.
        var report = await format.ExportAsync(
            s_rows,
            s_customers,
            target,
            new ExcelExportOptions { MaxErrorDetails = 10 },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([["Id", "Name"], ["1", "Ada"], ["2", "Bob"]], Cells(TabularType.Excel, target, "Kunden"));
        using var document = OpenWorkbook(target);
        Assert.Equal(
            2U,
            document.WorkbookPart!.WorksheetParts.Single()
                .Worksheet!.GetFirstChild<SheetData>()!
                .Elements<Row>()
                .First()
                .RowIndex!.Value);
    }

    [Fact]
    public async Task ExportAsync_QueryWithoutAsynchronousEnumeration_IsAConfigurationErrorBeforeWriting()
    {
        // Arrange
        var target = new MemoryStream();

        // Act
        var report = await ExcelInstance.Format.ExportAsync(s_rows.AsQueryable(), s_customers, target, Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Configuration.Invalid,
                "The query does not support asynchronous enumeration; it would be read synchronously."),
            (report.Status, report.FatalError?.Code, report.FatalError?.Message));

        Assert.Equal(0, target.Length);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(-1, -1)]
    public async Task ExportAsync_StartCellBeforeTheFirstRowOrColumn_IsAConfigurationErrorBeforeWriting(
        int startRow,
        int startColumn
    )
    {
        // Arrange
        var target = new MemoryStream();

        // Act
        var report = await ExcelInstance.ExportAsync(
            s_rows,
            s_customers,
            target,
            new ExcelExportOptions
            {
                Layout = new ExcelLayoutOptions
                {
                    StartRow = startRow,
                    StartColumn = startColumn,
                },
            },
            Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Configuration.Invalid, "StartRow and StartColumn start at 1."),
            (report.Status, report.FatalError?.Code, report.FatalError?.Message));

        Assert.Equal(0, target.Length);
    }

    [Theory]
    [InlineData(null, "Table mode requires a non-empty header for every column.")]
    [InlineData(256, "Table headers have at most 255 characters.")]
    public async Task ExportAsync_TableWithAnInvalidHeader_IsAConfigurationErrorBeforeWriting(
        int? headerLength,
        string problem
    )
    {
        // Arrange
        var map = headerLength is { } length
            ? TabularMap
                .For<Customer>()
                .Column(x => x.Id, index: 0, configure: c => c.Header("Id"))
                .Column(x => x.Name, index: 1, configure: c => c.Header(new string('h', length)))
                .Build()
            : TabularMap
                .For<Customer>()
                .Column(x => x.Id, index: 0, configure: c => c.Header("Id"))
                .Column(x => x.Name, index: 1)
                .Build();

        var target = new MemoryStream();

        // Act
        var report = await ExcelInstance.ExportAsync(
            s_rows,
            map,
            target,
            new ExcelExportOptions
            {
                WriteHeader = true,
                Layout = new ExcelLayoutOptions { Mode = ExcelLayoutMode.Table },
            },
            Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Configuration.Invalid, problem),
            (report.Status, Assert.Single(report.Errors)
                .Code, report.Errors[0].Message));

        Assert.Equal(0, target.Length);
    }

    [Fact]
    public async Task ExportAsync_TableHeaderOfTheMaximumLength_IsWrittenAsTheColumnName()
    {
        // Arrange
        var header = new string('h', 255);
        var map = TabularMap
            .For<Customer>()
            .Column(x => x.Id, index: 0, configure: c => c.Header("Id"))
            .Column(x => x.Name, index: 1, configure: c => c.Header(header))
            .Build();

        var target = new MemoryStream();

        // Act
        var report = await ExcelInstance.ExportAsync(
            s_rows,
            map,
            target,
            new ExcelExportOptions
            {
                WriteHeader = true,
                Layout = new ExcelLayoutOptions { Mode = ExcelLayoutMode.Table },
            },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        using var document = OpenWorkbook(target);
        Assert.Equal(
            ["Id", header],
            document.WorkbookPart!
                .WorksheetParts
                .Single()
                .TableDefinitionParts
                .Single()
                .Table!.TableColumns!
                .Elements<TableColumn>()
                .Select(column => column.Name!.Value));
    }

    private sealed record Customer(
        int Id,
        string? Name
    );

    private sealed record Numbered(int Id);
}
