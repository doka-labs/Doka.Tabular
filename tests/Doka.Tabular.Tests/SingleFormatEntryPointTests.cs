using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>
/// The common entry points prepared for one format: calls of that format work, calls of the other format are
/// configuration reports of the missing format, and a missing format instance is an argument error.
/// </summary>
public sealed class SingleFormatEntryPointTests
{
    private static readonly TabularMap<Pair> s_map = TabularMap
        .For<Pair>()
        .Column(x => x.Name, index: 0)
        .Column(x => x.Count, index: 1)
        .Build();

    [Fact]
    public async Task ExportAsync_ExcelOnlyEntryPointAskedForExcel_ExportsTheRows()
    {
        // Arrange
        var export = new TabularExport(ExcelInstance.Format);

        // Act
        var (report, file) = await export.ExportAsync([new Pair("a", 1)], s_map, TabularType.Excel, Token);

        // Assert
        await using var owned = file;
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([["a", "1"]], Cells(TabularType.Excel, file!));
    }

    [Fact]
    public async Task ExportAsync_ExcelOnlyEntryPointAskedForCsvToAStream_IsAConfigurationReportWithoutOutput()
    {
        // Arrange
        var target = new MemoryStream();

        // Act
        var report = await new TabularExport(ExcelInstance.Format).ExportAsync(
            [new Pair("a", 1)],
            s_map,
            target,
            TabularType.Csv,
            Token);

        // Assert
        Assert.Equal((ReportStatus.Failed, false), (report.Status, report.IsComplete));
        Assert.Equal(TabularErrorCodes.Configuration.Invalid, report.FatalError?.Code);
        Assert.Contains("Csv", report.FatalError!.Message, StringComparison.Ordinal);
        Assert.Equal((StreamOutputState.NotWritten, null), (report.StreamOutput, report.PathOutput));
        Assert.Equal(0, target.Length);
    }

    [Fact]
    public async Task ExportAsync_ExcelOnlyEntryPointAskedForCsvToAPath_IsAConfigurationReportWithoutFile()
    {
        // Arrange
        var directory = Directory.CreateTempSubdirectory("tabular-tests-")
            .FullName;

        var path = Path.Combine(directory, "out.csv");
        try
        {
            // Act
            var report = await new TabularExport(ExcelInstance.Format).ExportAsync(
                [new Pair("a", 1)],
                s_map,
                path,
                TabularType.Csv,
                Token);

            // Assert
            Assert.Equal(TabularErrorCodes.Configuration.Invalid, report.FatalError?.Code);
            Assert.Equal((PathOutputState.NotPublished, null), (report.PathOutput, report.StreamOutput));
            Assert.Empty(Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ExportAsync_ExcelOnlyEntryPointAskedForBufferedCsv_IsAConfigurationReportWithoutFile()
    {
        // Act
        var (report, file) = await new TabularExport(ExcelInstance.Format).ExportAsync(
            [new Pair("a", 1)],
            s_map,
            TabularType.Csv,
            new TabularExportOptions { MaxErrorDetails = 0 },
            Token);

        // Assert
        Assert.Null(file);
        Assert.Equal(TabularErrorCodes.Configuration.Invalid, report.FatalError?.Code);
        Assert.Equal((0, 1L, 1L), (report.Errors.Count, report.TotalErrorCount, report.OmittedErrorCount));
        Assert.Equal((null, null), (report.PathOutput, report.StreamOutput));
    }

    [Fact]
    public void Constructor_ExportWithoutExcelFormat_IsAnArgumentError()
    {
        // Act
        var exception = Record.Exception(() => new TabularExport((ExcelFormat)null!));

        // Assert
        Assert.Equal(
            "excel",
            Assert.IsType<ArgumentNullException>(exception)
                .ParamName);
    }

    [Fact]
    public async Task ImportAsync_ExcelOnlyEntryPointAskedForExcel_ImportsTheRows()
    {
        // Arrange
        var import = new TabularImport(ExcelInstance.Format);

        // Act
        var report = await import.ImportAsync(Workbook(("Sheet1", [["a", 1]])), TabularType.Excel, s_map, Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Pair("a", 1)], report.Items);
    }

    [Fact]
    public async Task ImportAsync_ExcelOnlyEntryPointAskedForCsv_IsAConfigurationReportWithoutReading()
    {
        // Arrange
        var input = TestInput.Utf8("a,1");

        // Act
        var report = await new TabularImport(ExcelInstance.Format).ImportAsync(
            input,
            TabularType.Csv,
            s_map,
            new TabularImportOptions
            {
                MaxErrorDetails = 1,
                Csv = new CsvImportOptions { MaxErrorDetails = 0 },
            },
            Token);

        // Assert
        Assert.Equal((ReportStatus.Failed, 0L), (report.Status, report.RowsRead));
        Assert.Equal((0, 1L, 1L), (report.Errors.Count, report.TotalErrorCount, report.OmittedErrorCount));
        Assert.Empty(report.Items!);
        Assert.Equal(0, input.Position);
    }

    [Fact]
    public async Task ImportAsync_ExcelOnlyEntryPointAskedForCsvWithoutOptions_ReportsTheMissingFormat()
    {
        // Act
        var report = await new TabularImport(ExcelInstance.Format).ImportAsync(
            TestInput.Utf8("a,1"),
            TabularType.Csv,
            s_map,
            Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Configuration.Invalid, error.Code);
        Assert.Contains("Csv", error.Message, StringComparison.Ordinal);
        Assert.Equal(0, report.RowsRead);
    }

    [Fact]
    public async Task ImportAsync_CsvOnlyEntryPointAskedForExcelWithoutOptions_ReportsTheMissingFormat()
    {
        // Act
        var report = await new TabularImport(CsvInstance).ImportAsync(
            Workbook(("Sheet1", [["a", 1]])),
            TabularType.Excel,
            s_map,
            Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Configuration.Invalid, error.Code);
        Assert.Contains("Excel", error.Message, StringComparison.Ordinal);
        Assert.Equal(0, report.RowsRead);
    }

    [Fact]
    public void Constructor_ImportWithoutExcelFormat_IsAnArgumentError()
    {
        // Act
        var exception = Record.Exception(() => new TabularImport((ExcelFormat)null!));

        // Assert
        Assert.Equal(
            "excel",
            Assert.IsType<ArgumentNullException>(exception)
                .ParamName);
    }

    private sealed record Pair(
        string Name,
        int Count
    );
}
