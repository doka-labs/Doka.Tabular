using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

public sealed partial class ProgressTests
{
    private static readonly TabularSheetName s_first = TabularSheetName.Create("First");

    private static readonly TabularSheetName s_second = TabularSheetName.Create("Second");

    private static MemoryStream TwoSheets() => Workbook(("First", Rows(2)), ("Second", Rows(1)));

    [Fact]
    public async Task ImportAsync_WorkbookWithoutTargets_ReportsEverySheetWithItsNameAndCountsAcrossSheets()
    {
        // Arrange
        var progress = new RecordingProgress();
        var sheets = ExcelImport.Create();
        sheets.Add(s_first, s_map);
        sheets.Add(s_second, s_map);

        // Act
        var report = await ExcelInstance.Format.ImportAsync(
            TwoSheets(),
            sheets.Build(),
            new ExcelWorkbookImportOptions { Progress = progress },
            Token);

        // Assert
        Assert.Equal(
            [TabularProgressPhase.Reading, TabularProgressPhase.Reading, TabularProgressPhase.Completed],
            progress.Phases());

        Assert.Equal([s_first, s_second, null], progress.Reports.Select(item => item.SheetName));
        Assert.Equal([0L, 2L, 3L], progress.Reports.Select(item => item.RowsRead));
        Assert.Equal(
            (ReportStatus.Succeeded, 3L, 3L),
            (report.Status, report.RowsImported, progress.Last()
                .RowsWritten));
    }

    [Fact]
    public async Task ImportAsync_StrictWorkbookIntoOneWriter_ChecksEverySheetThenWritesThemWithTheirNames()
    {
        // Arrange
        var progress = new RecordingProgress();
        var writer = new RecordingBatchWriter<Article>();
        var batches = new TabularBatchOptions { BatchSize = 2 };
        var sheets = ExcelImport.Create();
        sheets.Add(s_first, s_map, TabularBatchDestination.For(writer, batches));
        sheets.Add(s_second, s_map, TabularBatchDestination.For(writer, batches));

        // Act
        var report = await ExcelInstance.Format.ImportAsync(
            TwoSheets(),
            sheets.Build(),
            new ExcelWorkbookImportOptions { Progress = progress },
            Token);

        // Assert
        Assert.Equal(
            [
                TabularProgressPhase.Checking, TabularProgressPhase.Checking, TabularProgressPhase.Writing,
                TabularProgressPhase.Writing, TabularProgressPhase.Writing, TabularProgressPhase.Completed,
            ],
            progress.Phases());

        Assert.Equal(
            [s_first, s_second, s_first, s_second, s_second, null],
            progress.Reports.Select(item => item.SheetName));

        Assert.Equal([0L, 0L, 0L, 2L, 3L, 3L], progress.Reports.Select(item => item.RowsWritten));
        Assert.Equal((ReportStatus.Succeeded, 3L), (report.Status, report.RowsImported));
    }

    [Fact]
    public async Task ImportAsync_WorkbookCallbackThrows_FailsWithCallbackFailed()
    {
        // Arrange
        var progress = ThrowingWhen(report => report.SheetName == s_second);
        var sheets = ExcelImport.Create();
        sheets.Add(s_first, s_map);
        sheets.Add(s_second, s_map);

        // Act
        var report = await ExcelInstance.Format.ImportAsync(
            TwoSheets(),
            sheets.Build(),
            new ExcelWorkbookImportOptions { Progress = progress },
            Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Callback.Failed, 2),
            (report.Status, report.FatalError?.Code, progress.Reports.Count));
    }
}
