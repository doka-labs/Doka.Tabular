namespace Doka.Tabular.Tests;

/// <summary>
/// The option follows the precedence of the other CSV options: a call value wins over the default of the format
/// instance, and an unset call value takes it. The common entry points pass the inner CSV value on; Excel cells stay
/// unchanged.
/// </summary>
public sealed partial class FormulaNeutralizationTests
{
    private static readonly CsvFormat s_neutralizingByDefault = new(
        new CsvFormatOptions
        {
            Export = new CsvExportOptions { NeutralizeFormulas = true },
            Import = new CsvImportOptions { NeutralizeFormulas = true },
        });

    [Fact]
    public async Task ExportAsync_FormatDefaultOnAndCallUnset_WritesThePrefix()
    {
        // Act
        var (report, text) = await ExportAsync(
            s_neutralizingByDefault,
            [new Note("=1")],
            s_notes,
            new CsvExportOptions());

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal("'=1", text);
    }

    [Fact]
    public async Task ExportAsync_FormatDefaultOnAndCallOff_WritesTheTextUnchanged()
    {
        // Act
        var (report, text) = await ExportAsync(
            s_neutralizingByDefault,
            [new Note("=1")],
            s_notes,
            new CsvExportOptions { NeutralizeFormulas = false });

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal("=1", text);
    }

    [Fact]
    public async Task ImportAsync_FormatDefaultOnAndCallUnset_RemovesTheQuote()
    {
        // Act
        var report = await s_neutralizingByDefault.ImportAsync(
            TestInput.Utf8("'=1"),
            s_notes,
            new CsvImportOptions(),
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(
            "=1",
            Assert.Single(report.Items!)
                .Text);
    }

    [Fact]
    public async Task ImportAsync_FormatDefaultOnAndCallOff_KeepsTheQuote()
    {
        // Act
        var report = await s_neutralizingByDefault.ImportAsync(
            TestInput.Utf8("'=1"),
            s_notes,
            new CsvImportOptions { NeutralizeFormulas = false },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(
            "'=1",
            Assert.Single(report.Items!)
                .Text);
    }

    [Fact]
    public async Task ExportAsync_CommonEntryPointWithTheInnerCsvOption_WritesThePrefix()
    {
        // Arrange
        var target = new MemoryStream();

        // Act
        var report = await new TabularExport(s_csv).ExportAsync(
            [new Note("=1")],
            s_notes,
            target,
            TabularType.Csv,
            new TabularExportOptions { Csv = s_neutralizing },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal("'=1", TestInput.Utf8Text(target));
    }

    [Fact]
    public async Task ImportAsync_CommonEntryPointWithTheInnerCsvOption_RemovesTheQuote()
    {
        // Act
        var report = await new TabularImport(s_csv).ImportAsync(
            TestInput.Utf8("'=1"),
            TabularType.Csv,
            s_notes,
            new TabularImportOptions { Csv = s_removing },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(
            "=1",
            Assert.Single(report.Items!)
                .Text);
    }

    [Fact]
    public async Task ExportAsync_CommonEntryPointExcelWithTheInnerCsvOption_WritesTheTextCellUnchanged()
    {
        // Arrange
        var target = new MemoryStream();

        // Act
        var report = await new TabularExport(s_csv, TestFiles.ExcelInstance.Format).ExportAsync(
            [new Note("=1")],
            s_notes,
            target,
            TabularType.Excel,
            new TabularExportOptions { Csv = s_neutralizing },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([["=1"]], TestFiles.Cells(TabularType.Excel, target));
        Assert.Equal(["inlineStr"], TestFiles.CellTypes(target, 1));
    }
}
