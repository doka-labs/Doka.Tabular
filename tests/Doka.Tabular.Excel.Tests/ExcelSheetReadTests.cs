using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Excel.Tests;

/// <summary>
/// Reading one worksheet: a missing part, a missing header row, row numbers taken from cell references, and stored
/// cell forms Excel and other producers write.
/// </summary>
public sealed class ExcelSheetReadTests
{
    private static readonly TabularMap<Row> s_rows = TabularMap
        .For<Row>()
        .Column(x => x.Id, index: 0, configure: c => c.Header("Id"))
        .Column(x => x.Name, index: 1, configure: c => c.Header("Name"))
        .Build();

    private static readonly TabularMap<Number> s_numbers = TabularMap
        .For<Number>()
        .Column(x => x.Value, index: 0)
        .Build();

    private static readonly TabularMap<Text> s_texts = TabularMap
        .For<Text>()
        .Column(x => x.Value, index: 0, configure: c => c.IncludeSourceValue())
        .Build();

    private static ExcelImportOptions Partial => new() { Strategy = ImportStrategy.Partial };

    [Fact]
    public async Task ImportAsync_MissingWorksheetPart_IsADamagedWorksheet()
    {
        // Arrange
        var parts = RawPackage.Standard(string.Empty);
        parts.Remove("xl/worksheets/sheet1.xml");

        // Act
        var report = await ExcelInstance.ImportAsync(RawWorkbook.Zip(parts), s_rows, Partial, Token);

        // Assert
        Assert.Equal(
            (TabularErrorCodes.Parsing.InvalidSyntax, "The worksheet part of the ZIP container is damaged.", "Sheet1"),
            (report.FatalError?.Code, report.FatalError?.Message, report.FatalError?.Location.SheetName?.Value));

        Assert.Empty(report.Items!);
    }

    [Theory]
    [InlineData("""<row r="2"><c r="A2"><v>1</v></c><c r="B2" t="inlineStr"><is><t>a</t></is></c></row>""")]
    [InlineData("")]
    public async Task ImportAsync_HeaderBindingWithoutAHeaderRow_ReportsEveryMissingHeader(
        string rows
    )
    {
        // Act
        var report = await ExcelInstance.ImportAsync(
            RawWorkbook.Create(rows),
            s_rows,
            Partial with { Binding = ColumnBinding.ByHeaderName },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Equal(
            [(TabularErrorCodes.Schema.MissingColumn, 1L), (TabularErrorCodes.Schema.MissingColumn, 1L)],
            report.Errors.Select(error => (error.Code, error.Location.RowNumber ?? 0)));

        Assert.Empty(report.Items!);
    }

    [Fact]
    public async Task ImportAsync_EmptySheetWithIndexBindingAndHeader_SucceedsWithoutRecords()
    {
        // Act
        var report = await ExcelInstance.ImportAsync(
            RawWorkbook.Create(string.Empty),
            s_rows,
            Partial with { Binding = ColumnBinding.ByIndexWithHeader },
            Token);

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 0L), (report.Status, report.RowsRead));
        Assert.Empty(report.Errors);
    }

    [Theory]
    [InlineData(3, 3)]
    [InlineData(4, 4)]
    public async Task ImportAsync_RowWithoutNumber_TakesItFromItsFirstCellReference(
        int row,
        int expected
    )
    {
        // Arrange
        var file = RawWorkbook.Create("""<row><c r="A3"><v>3</v></c></row><row><c><v>4</v></c></row>""");

        // Act
        var report = await ExcelInstance.ImportAsync(
            file,
            s_numbers,
            new ExcelImportOptions
            {
                StartRow = row,
                EndRow = row,
            },
            Token);

        // Assert
        Assert.Equal(
            expected,
            Assert.Single(report.Items!)
                .Value);
    }

    [Fact]
    public async Task ImportAsync_CellReferenceWithoutRowDigits_FollowsThePreviousRow()
    {
        // Arrange
        var file = RawWorkbook.Create("""<row r="1"><c r="A1"><v>1</v></c></row><row><c r="A"><v>2</v></c></row>""");

        // Act
        var report = await ExcelInstance.ImportAsync(file, s_numbers, new ExcelImportOptions { StartRow = 2 }, Token);

        // Assert
        Assert.Equal(
            2,
            Assert.Single(report.Items!)
                .Value);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("x")]
    [InlineData("-1")]
    public async Task ImportAsync_InvalidSharedStringIndex_IsASyntaxErrorOfTheWorksheet(
        string index
    )
    {
        // Arrange
        var file = RawWorkbook.Create(
            $"""<row r="1"><c r="A1" t="s"><v>{index}</v></c></row>""",
            "<si><t>only</t></si>");

        // Act
        var report = await ExcelInstance.ImportAsync(file, s_texts, Partial, Token);

        // Assert
        Assert.Equal(
            (TabularErrorCodes.Parsing.InvalidSyntax,
                "The worksheet contains an invalid cell: A shared string index is invalid."),
            (report.FatalError?.Code, report.FatalError?.Message));

        Assert.Empty(report.Items!);
    }

    [Fact]
    public async Task ImportAsync_ValueElementBetweenInlineRuns_KeepsTheRunsTogether()
    {
        // Arrange
        // WHY: Not valid SpreadsheetML, but readable; the value between the runs must not split the text.
        var file = RawWorkbook.Create(
            """<row r="1"><c r="A1" t="inlineStr"><is><r><t>ab</t></r></is><v>9</v><is><r><t>cd</t></r></is></c></row>""");

        // Act
        var report = await ExcelInstance.ImportAsync(file, s_texts, Token);

        // Assert
        Assert.Equal(
            "abcd",
            Assert.Single(report.Items!)
                .Value);
    }

    [Fact]
    public async Task ImportAsync_InlineStringWithoutText_IsAnEmptyText()
    {
        // Arrange
        var file = RawWorkbook.Create("""<row r="1"><c r="A1" t="inlineStr"><is/></c></row>""");

        // Act
        var report = await ExcelInstance.ImportAsync(file, s_texts, Token);

        // Assert
        Assert.Equal(
            string.Empty,
            Assert.Single(report.Items!)
                .Value);
    }

    [Fact]
    public async Task ImportAsync_TextFormulaWithoutStoredResult_IsAnUnsupportedValue()
    {
        // Arrange
        var file = RawWorkbook.Create("""<row r="1"><c r="A1" t="str"><f>"a"&amp;"b"</f></c></row>""");

        // Act
        var report = await ExcelInstance.ImportAsync(file, s_texts, Partial, Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(
            (TabularErrorCodes.Conversion.UnsupportedValue, "The formula has no stored result.", 1L),
            (error.Code, error.Message, error.Location.RowNumber));

        Assert.Empty(report.Items!);
    }

    [Theory]
    [InlineData("<v/>", "#N/A")]
    [InlineData("<v>#DIV/0!</v>", "#DIV/0!")]
    public async Task ImportAsync_ErrorCell_ReleasesItsErrorCode(
        string value,
        string code
    )
    {
        // Arrange
        // WHY: An error cell whose stored code is empty is the not-available error Excel shows for it.
        var file = RawWorkbook.Create($"""<row r="1"><c r="A1" t="e"><f>1/0</f>{value}</c></row>""");

        // Act
        var report = await ExcelInstance.ImportAsync(file, s_texts, Partial, Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal((TabularErrorCodes.Conversion.UnsupportedValue, code), (error.Code, error.SourceValue));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("1,5")]
    public async Task ImportAsync_InvalidNumericCell_IsASyntaxErrorOfTheWorksheet(
        string value
    )
    {
        // Arrange
        var file = RawWorkbook.Create($"""<row r="1"><c r="A1"><v>{value}</v></c></row>""");

        // Act
        var report = await ExcelInstance.ImportAsync(file, s_numbers, Partial, Token);

        // Assert
        Assert.Equal(
            (TabularErrorCodes.Parsing.InvalidSyntax,
                "The worksheet contains an invalid cell: A numeric cell is invalid."),
            (report.FatalError?.Code, report.FatalError?.Message));

        Assert.Empty(report.Items!);
    }

    [Fact]
    public async Task ImportAsync_StoredValueBelowSevenTimesTheNextLength_IsRead()
    {
        // Arrange
        // WHY: An escape spells one character with seven, so a stored text is certainly too long only from seven times
        // one more than the limit on; 13 stored characters may still decode to one.
        var format = new ExcelFormat(new ExcelFormatOptions { MaxFieldCharacters = 1 });
        var file = RawWorkbook.Create("""<row r="1"><c r="A1"><v>1.00000000000</v></c></row>""");

        // Act
        var report = await format.ImportAsync(file, s_numbers, Token);

        // Assert
        Assert.Equal(
            1,
            Assert.Single(report.Items!)
                .Value);
    }

    [Fact]
    public async Task ImportAsync_StoredValueOfSevenTimesTheNextLength_IsALimitError()
    {
        // Arrange
        // WHY: 14 stored characters decode to at least two; a numeric value has no decoded check, so this is the
        // stored length check alone.
        var format = new ExcelFormat(new ExcelFormatOptions { MaxFieldCharacters = 1 });
        var file = RawWorkbook.Create("""<row r="1"><c r="A1"><v>1.000000000000</v></c></row>""");

        // Act
        var report = await format.ImportAsync(file, s_numbers, Token);

        // Assert
        Assert.Equal(TabularErrorCodes.Resource.LimitExceeded, report.FatalError?.Code);
        Assert.Empty(report.Items!);
    }

    // WHY: The map binds the constructor by reflection; these tests check sheets that yield no record, so no code
    // creates an instance.
    // ReSharper disable once ClassNeverInstantiated.Local
    private sealed record Row(
        int Id,
        string Name
    );

    // WHY: Only the import creates instances, through the constructor the map binds by reflection.
    // ReSharper disable once ClassNeverInstantiated.Local
    private sealed record Number(double Value);

    // WHY: Only the import creates instances, through the constructor the map binds by reflection.
    // ReSharper disable once ClassNeverInstantiated.Local
    private sealed record Text(string? Value);
}
