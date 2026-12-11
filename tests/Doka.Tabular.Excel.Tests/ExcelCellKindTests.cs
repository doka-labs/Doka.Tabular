using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Excel.Tests;

/// <summary>Boolean, number, and error cells of a workbook in Boolean and text fields.</summary>
public sealed class ExcelCellKindTests
{
    private static readonly ExcelFormat s_format = new(new ExcelFormatOptions());

    private static readonly TabularMap<Flag> s_flags = TabularMap
        .For<Flag>()
        .Column(x => x.Value, index: 0)
        .Build();

    private static readonly TabularMap<Label> s_labels = TabularMap
        .For<Label>()
        .Column(x => x.Text, index: 0)
        .Build();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static ExcelImportOptions Partial => new() { Strategy = ImportStrategy.Partial };

    [Theory]
    [InlineData("1", true)]
    [InlineData("0", false)]
    public async Task ImportAsync_BooleanCellInABooleanField_IsTheBoolean(
        string stored,
        bool expected
    )
    {
        // Arrange
        var workbook = RawWorkbook.Create($"""<row r="1"><c r="A1" t="b"><v>{stored}</v></c></row>""");

        // Act
        var report = await s_format.ImportAsync(workbook, s_flags, Partial, Token);

        // Assert
        Assert.Empty(report.Errors);
        Assert.Equal(
            expected,
            Assert.Single(report.Items!)
                .Value);
    }

    [Theory]
    [InlineData("#N/A")]
    [InlineData("#DIV/0!")]
    public async Task ImportAsync_ErrorCellInABooleanField_IsAnUnsupportedValue(
        string stored
    )
    {
        // Arrange
        var workbook = RawWorkbook.Create($"""<row r="1"><c r="A1" t="e"><v>{stored}</v></c></row>""");

        // Act
        var report = await s_format.ImportAsync(workbook, s_flags, Partial, Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Conversion.UnsupportedValue, error.Code);
        Assert.Equal("The cell contains an Excel error value.", error.Message);
        Assert.Empty(report.Items!);
    }

    [Fact]
    public async Task ImportAsync_NumberCellInATextField_IsItsNumberText()
    {
        // Arrange
        var workbook = RawWorkbook.Create("""<row r="1"><c r="A1"><v>1</v></c></row>""");

        // Act
        var report = await s_format.ImportAsync(workbook, s_labels, Partial, Token);

        // Assert
        Assert.Empty(report.Errors);
        Assert.Equal(
            "1",
            Assert.Single(report.Items!)
                .Text);
    }

    [Theory]
    [InlineData("1", "TRUE")]
    [InlineData("0", "FALSE")]
    public async Task ImportAsync_BooleanCellInATextField_IsItsExcelText(
        string stored,
        string expected
    )
    {
        // Arrange
        var workbook = RawWorkbook.Create($"""<row r="1"><c r="A1" t="b"><v>{stored}</v></c></row>""");

        // Act
        var report = await s_format.ImportAsync(workbook, s_labels, Partial, Token);

        // Assert
        Assert.Empty(report.Errors);
        Assert.Equal(
            expected,
            Assert.Single(report.Items!)
                .Text);
    }

    [Theory]
    [InlineData("1", "TRUE")]
    [InlineData("0", "FALSE")]
    public async Task ImportAsync_BooleanCellInANullableTextField_IsItsExcelText(
        string stored,
        string expected
    )
    {
        // Arrange
        var workbook = RawWorkbook.Create($"""<row r="1"><c r="A1" t="b"><v>{stored}</v></c></row>""");

        // Act
        var report = await s_format.ImportAsync(workbook, OptionalLabels(_ => { }), Partial, Token);

        // Assert
        Assert.Empty(report.Errors);
        Assert.Equal(
            expected,
            Assert.Single(report.Items!)
                .Text);
    }

    [Theory]
    [InlineData("""<c r="A1" t="b"><v>1</v></c>""", "__TRUE")]
    [InlineData("""<c r="A1" t="b"><v>0</v></c>""", "_FALSE")]
    [InlineData("""<c r="A1"><v>1</v></c>""", "_____1")]
    public async Task ImportAsync_NativeCellInAPaddedTextField_IsItsPaddedText(
        string cell,
        string expected
    )
    {
        // Arrange
        var workbook = RawWorkbook.Create($"""<row r="1">{cell}</row>""");

        // Act
        var report = await s_format.ImportAsync(
            workbook,
            OptionalLabels(c => c.PadLeft(totalWidth: 6, paddingChar: '_')),
            Partial,
            Token);

        // Assert
        Assert.Empty(report.Errors);
        Assert.Equal(
            expected,
            Assert.Single(report.Items!)
                .Text);
    }

    [Theory]
    [InlineData("""<c r="A1" t="b"><v>1</v></c>""", "TRUE")]
    [InlineData("""<c r="A1"><v>1</v></c>""", "1")]
    public async Task ImportAsync_NativeCellEqualToTheNullTextOfATextField_IsItsTextNotNull(
        string cell,
        string expected
    )
    {
        // Arrange
        // WHY: The null marker is a text of the file; a native cell has no text to compare, so Boolean cells follow
        // number cells.
        var workbook = RawWorkbook.Create($"""<row r="1">{cell}</row>""");

        // Act
        var report = await s_format.ImportAsync(
            workbook,
            OptionalLabels(c => c
                .NullText(expected)
                .EmptyTranslationKey("none")),
            Partial with { Translations = new Dictionary<string, string> { ["none"] = expected } },
            Token);

        // Assert
        Assert.Empty(report.Errors);
        Assert.Equal(
            expected,
            Assert.Single(report.Items!)
                .Text);
    }

    [Fact]
    public async Task ImportAsync_BooleanCellInATrimmedEmptyAsNullTextField_IsItsExcelText()
    {
        // Arrange
        var workbook = RawWorkbook.Create("""<row r="1"><c r="A1" t="b"><v>0</v></c></row>""");

        // Act
        var report = await s_format.ImportAsync(
            workbook,
            OptionalLabels(c => c
                .Trim()
                .EmptyStringAsNull()),
            Partial,
            Token);

        // Assert
        Assert.Empty(report.Errors);
        Assert.Equal(
            "FALSE",
            Assert.Single(report.Items!)
                .Text);
    }

    [Theory]
    [InlineData("#N/A")]
    [InlineData("#VALUE!")]
    public async Task ImportAsync_ErrorCellInATextField_IsAnUnsupportedValue(
        string stored
    )
    {
        // Arrange
        var workbook = RawWorkbook.Create($"""<row r="1"><c r="A1" t="e"><v>{stored}</v></c></row>""");

        // Act
        var report = await s_format.ImportAsync(workbook, s_labels, Partial, Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Conversion.UnsupportedValue, error.Code);
        Assert.Equal("The cell contains an Excel error value.", error.Message);
        Assert.Empty(report.Items!);
    }

    [Theory]
    [InlineData("TRUE")]
    [InlineData("FALSE")]
    public async Task ExportAsync_TextTrueOrFalseInATextField_IsATextCell(
        string text
    )
    {
        // Arrange
        var target = new MemoryStream();

        // Act
        var report = await s_format.ExportAsync([new Label(text)], s_labels, target, Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(["inlineStr"], CellTypes(target, 1));
        Assert.Equal(text, Cells(TabularType.Excel, target)[0][0]);
    }

    private static TabularMap<OptionalLabel> OptionalLabels(
        Action<TabularColumnBuilder<string?>> configure
    ) => TabularMap
        .For<OptionalLabel>()
        .Column(x => x.Text, index: 0, configure: configure)
        .Build();

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    private sealed record Flag(bool Value);

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    private sealed record Label(string Text);

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    private sealed record OptionalLabel(string? Text);
}
