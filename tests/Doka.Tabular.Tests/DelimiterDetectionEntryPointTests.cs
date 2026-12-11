using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>
/// Delimiter candidates at the common entry point: the inner CSV options carry them to a CSV import, and Excel and
/// workbook imports neither use them nor report a delimiter.
/// </summary>
public sealed class DelimiterDetectionEntryPointTests
{
    private static readonly TabularMap<Pair> s_map = TabularMap
        .For<Pair>()
        .Column(x => x.Left, index: 0)
        .Column(x => x.Right, index: 1)
        .Build();

    private static readonly TabularImportOptions s_options = new()
    {
        Strategy = ImportStrategy.Strict,
        Csv = new CsvImportOptions { DelimiterCandidates = [';', ','] },
    };

    [Fact]
    public async Task ImportAsync_CsvWithInnerCandidates_DetectsTheDelimiter()
    {
        // Act
        var report = await Import.ImportAsync(TestInput.Utf8("a;1\nb;2"), TabularType.Csv, s_map, s_options, Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Pair("a", 1), new Pair("b", 2)], report.Items);
        Assert.Equal(';', report.CsvDelimiter);
    }

    [Fact]
    public async Task ImportAsync_CsvWithAmbiguousInnerCandidates_IsAFormatMismatch()
    {
        // Act
        var report = await Import.ImportAsync(TestInput.Utf8("a;b,1"), TabularType.Csv, s_map, s_options, Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Equal(
            TabularErrorCodes.Schema.FormatMismatch,
            Assert.Single(report.Errors)
                .Code);

        Assert.Null(report.CsvDelimiter);
    }

    [Fact]
    public async Task ImportAsync_ExcelWithInnerCsvCandidates_IgnoresThemAndReportsNoDelimiter()
    {
        // Act
        var report = await Import.ImportAsync(
            Workbook(("Sheet1", [["a;b", 1]])),
            TabularType.Excel,
            s_map,
            s_options,
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Pair("a;b", 1)], report.Items);
        Assert.Null(report.CsvDelimiter);
    }

    [Fact]
    public async Task ImportAsync_Workbook_ReportsNoDelimiterPerSheet()
    {
        // Arrange
        var definition = ExcelImport.Create();
        var sheet = definition.Add(TabularSheetName.Create("Sheet1"), s_map);

        // Act
        var report = await ExcelInstance.Format.ImportAsync(
            Workbook(("Sheet1", [["a;b", 1]])),
            definition.Build(),
            Token);

        // Assert
        var sheetReport = report.Get(sheet);
        Assert.Equal(ReportStatus.Succeeded, sheetReport.Status);
        Assert.Equal([new Pair("a;b", 1)], sheetReport.Items);
        Assert.Null(sheetReport.CsvDelimiter);
    }

    private sealed record Pair(
        string Left,
        int Right
    );
}
