using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

public sealed partial class ProgressTests
{
    private static Article[] Articles(
        int count
    ) =>
    [
        .. Enumerable
            .Range(1, count)
            .Select(number => new Article($"A{number}", number)),
    ];

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ExportAsync_MoreThanTheInterval_ReportsWritingEveryThousandRowsAndCompleted(
        TabularType type
    )
    {
        // Arrange
        var progress = new RecordingProgress();

        // Act
        var result = await Export.ExportAsync(
            Articles(2500),
            s_map,
            type,
            new TabularExportOptions { Progress = progress },
            Token);

        // Assert
        Assert.Equal(
            [
                TabularProgressPhase.Writing, TabularProgressPhase.Writing, TabularProgressPhase.Writing,
                TabularProgressPhase.Completed,
            ],
            progress.Phases());

        Assert.Equal([0L, 1000L, 2000L, 2500L], progress.Reports.Select(item => item.RowsWritten));
        Assert.Equal([0L, 1000L, 2000L, 2500L], progress.Reports.Select(item => item.RowsRead));
        Assert.All(
            progress.Reports,
            item => Assert.Equal(
                (0L, (long?)null, (long?)null, (TabularSheetName?)null),
                (item.RowsRejected, item.BytesRead, item.TotalBytes, item.SheetName)));

        Assert.Equal((ReportStatus.Succeeded, 2500L), (result.Report.Status, result.Report.RowsWritten));
    }

    [Fact]
    public async Task ExportAsync_Workbook_ReportsEverySheetWithItsNameAndCountsAcrossSheets()
    {
        // Arrange
        var progress = new RecordingProgress();
        var first = TabularSheetName.Create("First");
        var second = TabularSheetName.Create("Second");
        var sheets = ExcelExport.Create();
        sheets.Add(first, Articles(1200), s_map);
        sheets.Add(second, Articles(300), s_map);

        // Act
        var result = await ExcelInstance.ExportAsync(
            sheets.Build(),
            new MemoryStream(),
            new ExcelWorkbookExportOptions { Progress = progress },
            Token);

        // Assert
        Assert.Equal([first, first, second, null], progress.Reports.Select(item => item.SheetName));
        Assert.Equal([0L, 1000L, 1200L, 1500L], progress.Reports.Select(item => item.RowsWritten));
        Assert.Equal(
            (TabularProgressPhase.Completed, ReportStatus.Succeeded, 1500L),
            (progress.Last()
                .Phase, result.Status, result.RowsWritten));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ExportAsync_CallbackThrowsWhileWriting_FailsWithCallbackFailedAndReturnsNoFile(
        TabularType type
    )
    {
        // Arrange
        var progress = ThrowingWhen(report => report.RowsWritten == 1000);

        // Act
        var result = type == TabularType.Csv
            ? await CsvInstance.ExportAsync(Articles(2500), s_map, new CsvExportOptions { Progress = progress }, Token)
            : await ExcelInstance.Format.ExportAsync(
                Articles(2500),
                s_map,
                new ExcelExportOptions { Progress = progress },
                Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Callback.Failed, 1000L),
            (result.Report.Status, result.Report.FatalError?.Code, result.Report.RowsWritten));

        Assert.Null(result.File);
        Assert.Equal(2, progress.Reports.Count);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ExportAsync_CallbackThrowsOnTheEnd_AddsTheErrorAndKeepsTheFile(
        TabularType type
    )
    {
        // Arrange
        var progress = ThrowingWhen(report => report.Phase == TabularProgressPhase.Completed);

        // Act
        var result = await Export.ExportAsync(
            Articles(3),
            s_map,
            type,
            new TabularExportOptions { Progress = progress },
            Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Succeeded, null, 3L),
            (result.Report.Status, result.Report.FatalError, result.Report.RowsWritten));

        Assert.Equal(
            TabularErrorCodes.Callback.Failed,
            Assert.Single(result.Report.Errors)
                .Code);

        Assert.NotNull(result.File);
    }
}
