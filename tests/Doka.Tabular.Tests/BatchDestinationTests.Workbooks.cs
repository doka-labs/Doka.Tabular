using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

public sealed partial class BatchDestinationTests
{
    private static readonly TabularSheetName s_first = TabularSheetName.Create("First");

    private static readonly TabularSheetName s_second = TabularSheetName.Create("Second");

    private static MemoryStream TwoSheets() => Workbook(("First", Rows(2)), ("Second", [["A3", 3]]));

    private static Task<ExcelWorkbookImportReport> ImportWorkbookAsync(
        ExcelImportBuilder sheets,
        ExcelWorkbookImportOptions options
    ) => ExcelInstance.Format.ImportAsync(TwoSheets(), sheets.Build(), options, Token);

    [Fact]
    public async Task ImportAsync_StrictWorkbookWithOneWriter_CompletesEverySheetOnce()
    {
        // Arrange
        var writer = new RecordingBatchWriter<Article>();
        var sheets = ExcelImport.Create();
        var first = sheets.Add(s_first, s_map, TabularBatchDestination.For(writer, Batches(2)));
        var second = sheets.Add(s_second, s_map, TabularBatchDestination.For(writer, Batches(2)));

        // Act
        var report = await ImportWorkbookAsync(sheets, new ExcelWorkbookImportOptions());

        // Assert
        Assert.Equal(["write 2", "write 1", "complete"], writer.Calls);
        Assert.Equal(Articles(1, 2, 3), writer.Stored);
        Assert.Equal(
            (ReportStatus.Succeeded, 3L, 2L, 1L),
            (report.Status, report.RowsImported, report.Get(first)
                .RowsImported, report.Get(second)
                .RowsImported));
    }

    [Fact]
    public async Task ImportAsync_StrictWorkbookWithARejectionInTheLastSheet_AbandonsTheRowsOfEverySheet()
    {
        // Arrange
        var writer = new RecordingBatchWriter<Article>
        {
            Answer = number => number == 2
                ? TabularBatchResult.Rejected([new TabularBatchRejection(0, s_locked)])
                : TabularBatchResult.Written,
        };

        var sheets = ExcelImport.Create();
        var first = sheets.Add(s_first, s_map, TabularBatchDestination.For(writer, Batches(2)));
        var second = sheets.Add(s_second, s_map, TabularBatchDestination.For(writer, Batches(2)));

        // Act
        var report = await ImportWorkbookAsync(
            sheets,
            new ExcelWorkbookImportOptions { IncludeRejectedRecordLocations = true });

        // Assert
        Assert.Equal(["write 2", "write 1", "abandon"], writer.Calls);
        Assert.Empty(writer.Stored);
        Assert.Equal(
            (ReportStatus.Failed, 0L, ReportStatus.Failed, 0L, ReportStatus.Failed, 1L),
            (report.Status, report.RowsImported, report.Get(first)
                .Status, report.Get(first)
                .RowsImported, report.Get(second)
                .Status, report.Get(second)
                .RowsRejected));

        Assert.Equal(
            (s_locked, s_second),
            (Assert.Single(report.Errors)
                .Code, report.Errors[0].Location.SheetName));

        Assert.Equal(
            [1L],
            report
                .Get(second)
                .RejectedRecordLocations
                .Select(record => record.RecordNumber));
    }

    [Fact]
    public async Task ImportAsync_StrictWorkbookWithFailedCompletion_CountsTheRowsOfEverySheetUncertain()
    {
        // Arrange
        var writer = new RecordingBatchWriter<Article> { FailCompletion = true };
        var sheets = ExcelImport.Create();
        var first = sheets.Add(s_first, s_map, TabularBatchDestination.For(writer, Batches(2)));
        var second = sheets.Add(s_second, s_map, TabularBatchDestination.For(writer, Batches(2)));

        // Act
        var report = await ImportWorkbookAsync(sheets, new ExcelWorkbookImportOptions());

        // Assert
        Assert.Equal(["write 2", "write 1", "complete"], writer.Calls);
        Assert.Equal(
            (ReportStatus.Failed, 0L, 3L, 2L, 1L, TabularErrorCodes.Persistence.CommitUnknown),
            (report.Status, report.RowsImported, report.RowsUncertain, report.Get(first)
                .RowsUncertain, report.Get(second)
                .RowsUncertain, report.FatalError?.Code));
    }

    [Fact]
    public async Task ImportAsync_StrictWorkbookWithTransactionPerSheet_CompletesEachSheet()
    {
        // Arrange
        var writer = new RecordingBatchWriter<Article>();
        var options = new TabularBatchOptions
        {
            BatchSize = 2,
            TransactionPerSheet = true,
        };

        var sheets = ExcelImport.Create();
        sheets.Add(s_first, s_map, TabularBatchDestination.For(writer, options));
        sheets.Add(s_second, s_map, TabularBatchDestination.For(writer, options));

        // Act
        var report = await ImportWorkbookAsync(sheets, new ExcelWorkbookImportOptions());

        // Assert
        Assert.Equal(["write 2", "complete", "write 1", "complete"], writer.Calls);
        Assert.Equal((ReportStatus.Succeeded, 3L), (report.Status, report.RowsImported));
    }

    [Fact]
    public async Task ImportAsync_StrictWorkbookWithTwoWritersInOneScope_IsAConfigurationErrorWithoutWriting()
    {
        // Arrange
        var firstWriter = new RecordingBatchWriter<Article>();
        var secondWriter = new RecordingBatchWriter<Article>();
        var sheets = ExcelImport.Create();
        sheets.Add(s_first, s_map, TabularBatchDestination.For(firstWriter, Batches(2)));
        sheets.Add(s_second, s_map, TabularBatchDestination.For(secondWriter, Batches(2)));

        // Act
        var report = await ImportWorkbookAsync(sheets, new ExcelWorkbookImportOptions());

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Configuration.Invalid,
                "A strict workbook import whose write targets do not share one transaction cannot be atomic; use write targets with one shared transaction or TransactionPerSheet."),
            (report.Status, Assert.Single(report.Errors)
                .Code, report.Errors[0].Message));

        Assert.Empty(firstWriter.Calls.Concat(secondWriter.Calls));
    }

    [Fact]
    public async Task ImportAsync_StrictWorkbookWithTwoWritersPerSheet_CompletesEachWriter()
    {
        // Arrange
        var firstWriter = new RecordingBatchWriter<Article>();
        var secondWriter = new RecordingBatchWriter<Article>();
        var options = new TabularBatchOptions
        {
            BatchSize = 2,
            TransactionPerSheet = true,
        };

        var sheets = ExcelImport.Create();
        sheets.Add(s_first, s_map, TabularBatchDestination.For(firstWriter, options));
        sheets.Add(s_second, s_map, TabularBatchDestination.For(secondWriter, options));

        // Act
        var report = await ImportWorkbookAsync(sheets, new ExcelWorkbookImportOptions());

        // Assert
        Assert.Equal(Articles(1, 2), firstWriter.Stored);
        Assert.Equal(Articles(3), secondWriter.Stored);
        Assert.Equal((ReportStatus.Succeeded, 3L), (report.Status, report.RowsImported));
    }

    [Fact]
    public async Task ImportAsync_StrictWorkbookWithMixedSheetSettings_IsAConfigurationErrorWithoutWriting()
    {
        // Arrange
        var writer = new RecordingBatchWriter<Article>();
        var sheets = ExcelImport.Create();
        sheets.Add(s_first, s_map, TabularBatchDestination.For(writer, Batches(2)));
        sheets.Add(
            s_second,
            s_map,
            TabularBatchDestination.For(writer, Batches(2) with { TransactionPerSheet = true }));

        // Act
        var report = await ImportWorkbookAsync(sheets, new ExcelWorkbookImportOptions());

        // Assert
        Assert.Equal(
            "All write targets of a workbook must use the same TransactionPerSheet setting.",
            Assert.Single(report.Errors)
                .Message);

        Assert.Empty(writer.Calls);
    }

    [Fact]
    public async Task ImportAsync_StrictWorkbookWithADelegateThatFailsInTheLastSheet_KeepsTheEarlierSheet()
    {
        // Arrange
        var calls = 0;
        var destination = TabularBatchDestination.For<Article>(
            (_, _) => ++calls == 2
                ? throw new InvalidOperationException("The store is offline.")
                : Task.CompletedTask,
            Batches(2));

        var sheets = ExcelImport.Create();
        var first = sheets.Add(s_first, s_map, destination);
        var second = sheets.Add(s_second, s_map, destination);

        // Act
        var report = await ImportWorkbookAsync(sheets, new ExcelWorkbookImportOptions());

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, 2L, 1L, 2L, 1L, TabularErrorCodes.Callback.Failed),
            (report.Status, report.RowsImported, report.RowsUncertain, report.Get(first)
                .RowsImported, report.Get(second)
                .RowsUncertain, report.FatalError?.Code));
    }

    [Fact]
    public async Task ImportAsync_PartialWorkbookWithRowMapSheet_PassesTheRowsOfEachSheet()
    {
        // Arrange
        var rows = RowMap.Create();
        var number = rows.Add(
            TabularMap
                .For<Code>()
                .Column(x => x.Text, index: 0)
                .Build());

        var writer = new RecordingBatchWriter<TabularRow>();
        List<Article> typed = [];
        var sheets = ExcelImport.Create();
        sheets.Add(
            s_first,
            s_map,
            TabularBatchDestination.For<Article>(
                (batch, _) =>
                {
                    typed.AddRange(batch);

                    return Task.CompletedTask;
                },
                Batches(1)));

        var second = sheets.Add(s_second, rows.Build(), TabularBatchDestination.For(writer, Batches(1)));

        // Act
        var report = await ImportWorkbookAsync(
            sheets,
            new ExcelWorkbookImportOptions { Strategy = ImportStrategy.Partial });

        // Assert
        Assert.Equal(Articles(1, 2), typed);
        Assert.Equal([new Code("A3")], writer.Stored.Select(row => row.Get(number)));

        Assert.Equal(
            (ReportStatus.Succeeded, 3L, 1L),
            (report.Status, report.RowsImported, report.Get(second)
                .RowsImported));
    }
}
