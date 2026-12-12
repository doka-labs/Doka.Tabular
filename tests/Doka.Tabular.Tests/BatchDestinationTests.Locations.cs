using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

public sealed partial class BatchDestinationTests
{
    private static IEnumerable<(Article Item, long RecordNumber, long RowNumber)> Located(
        IEnumerable<TabularItemLocation<Article>> locations
    ) => locations.Select(location => (location.Item, location.RecordNumber, location.RowNumber));

    private static (Article Item, long RecordNumber, long RowNumber)[] Expected(
        params int[] numbers
    ) =>
    [
        .. numbers.Select(number => (new Article($"A{number}", number), (long)number, (long)number)),
    ];

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_LocatedWriterInPartialImport_PassesEachRecordWithItsCoordinates(
        TabularType type
    )
    {
        // Arrange
        var writer = new RecordingBatchWriter<TabularItemLocation<Article>>();

        // Act
        var report = await ImportAsync(type, Rows(5), TabularBatchDestination.ForLocated(writer, Batches(2)), Partial);

        // Assert
        Assert.Equal(["write 2", "complete", "write 2", "complete", "write 1", "complete"], writer.Calls);
        Assert.Equal(Expected(1, 2, 3, 4, 5), Located(writer.Stored));
        Assert.Equal((ReportStatus.Succeeded, 5L), (report.Status, report.RowsImported));
        Assert.Null(report.Items);
        Assert.Null(report.ItemLocations);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_LocatedWriterAfterAnInvalidRecord_KeepsTheCoordinatesOfTheValidRecords(
        TabularType type
    )
    {
        // Arrange
        var writer = new RecordingBatchWriter<TabularItemLocation<Article>>();

        // Act
        var report = await ImportAsync(
            type,
            s_oneInvalid,
            TabularBatchDestination.ForLocated(writer, Batches(2)),
            Partial);

        // Assert
        Assert.Equal(Expected(1, 3, 4), Located(writer.Stored));
        Assert.Equal(
            (ReportStatus.CompletedWithErrors, 3L, 1L),
            (report.Status, report.RowsImported, report.RowsRejected));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_LocatedWriterInStrictImportWithAnInvalidRecord_ReceivesNothing(
        TabularType type
    )
    {
        // Arrange
        var writer = new RecordingBatchWriter<TabularItemLocation<Article>>();

        // Act
        var report = await ImportAsync(
            type,
            s_oneInvalid,
            TabularBatchDestination.ForLocated(writer, Batches(2)),
            new TabularImportOptions());

        // Assert
        Assert.Empty(writer.Calls);
        Assert.Equal((ReportStatus.Failed, 0L, 1L), (report.Status, report.RowsImported, report.RowsRejected));
    }

    [Fact]
    public async Task ImportAsync_LocatedWriterRejectsARow_ReportsItByItsIndexWithTheSameCoordinates()
    {
        // Arrange
        var writer = new RecordingBatchWriter<TabularItemLocation<Article>>
        {
            Answer = number => number == 2
                ? TabularBatchResult.Rejected([new TabularBatchRejection(0, s_locked)])
                : TabularBatchResult.Written,
        };

        // Act
        var report = await ImportAsync(
            TabularType.Csv,
            Rows(4),
            TabularBatchDestination.ForLocated(writer, Batches(2)),
            Partial with { IncludeRejectedRecordLocations = true });

        // Assert
        Assert.Equal(Expected(1, 2, 4), Located(writer.Stored));
        var error = Assert.Single(report.Errors);
        Assert.Equal(
            (s_locked, (long?)3, (long?)3),
            (error.Code, error.Location.RecordNumber, error.Location.RowNumber));

        Assert.Equal([3L], report.RejectedRecordLocations.Select(location => location.RecordNumber));
    }

    [Fact]
    public async Task ImportAsync_LocatedStrictWriterWithARejection_AbandonsEveryRecord()
    {
        // Arrange
        var writer = new RecordingBatchWriter<TabularItemLocation<Article>>
        {
            Answer = number => number == 2
                ? TabularBatchResult.Rejected([new TabularBatchRejection(0, s_locked)])
                : TabularBatchResult.Written,
        };

        // Act
        var report = await ImportAsync(
            TabularType.Csv,
            Rows(4),
            TabularBatchDestination.ForLocated(writer, Batches(2)),
            new TabularImportOptions());

        // Assert
        Assert.Equal(["write 2", "write 2", "abandon"], writer.Calls);
        Assert.Empty(writer.Stored);
        Assert.Equal((ReportStatus.Failed, 0L), (report.Status, report.RowsImported));
    }

    [Theory]
    [InlineData(1, new[] { 1, 1, 1 })]
    [InlineData(2, new[] { 2, 1 })]
    [InlineData(10, new[] { 3 })]
    public async Task ImportAsync_LocatedDelegateWithBatchSize_PassesTheCoordinatesInBatchesOfThatSize(
        int size,
        int[] expected
    )
    {
        // Arrange
        List<IReadOnlyList<TabularItemLocation<Article>>> batches = [];
        var destination = TabularBatchDestination.ForLocated<Article>(
            (batch, _) =>
            {
                batches.Add(batch);

                return Task.CompletedTask;
            },
            Batches(size));

        // Act
        var report = await ImportAsync(TabularType.Excel, Rows(3), destination, new TabularImportOptions());

        // Assert
        Assert.Equal(expected, batches.Select(batch => batch.Count));
        Assert.Equal(Expected(1, 2, 3), Located(batches.SelectMany(batch => batch)));
        Assert.Equal((ReportStatus.Succeeded, 3L), (report.Status, report.RowsImported));
    }

    [Fact]
    public async Task ImportAsync_LocatedWriterInAWorkbook_CountsTheCoordinatesPerSheet()
    {
        // Arrange
        var writer = new RecordingBatchWriter<TabularItemLocation<Article>>();
        var sheets = ExcelImport.Create();
        sheets.Add(s_first, s_map, TabularBatchDestination.ForLocated(writer, Batches(2)));
        sheets.Add(s_second, s_map, TabularBatchDestination.ForLocated(writer, Batches(2)));

        // Act
        var report = await ImportWorkbookAsync(sheets, new ExcelWorkbookImportOptions());

        // Assert
        Assert.Equal(["write 2", "write 1", "complete"], writer.Calls);
        Assert.Equal(
            [(new Article("A1", 1), 1L, 1L), (new Article("A2", 2), 2L, 2L), (new Article("A3", 3), 1L, 1L)],
            Located(writer.Stored));

        Assert.Equal((ReportStatus.Succeeded, 3L), (report.Status, report.RowsImported));
    }

    [Theory]
    [InlineData("writer", "writer")]
    [InlineData("writer options", "options")]
    [InlineData("write", "write")]
    [InlineData("write options", "options")]
    public void ForLocated_NullArgument_ThrowsNamingTheArgument(
        string argument,
        string expected
    )
    {
        // Arrange
        var writer = new RecordingBatchWriter<TabularItemLocation<Article>>();

        // Act
        var exception = Record.Exception(() => argument switch
        {
            "writer" => TabularBatchDestination.ForLocated<Article>(writer: null!, options: Batches(1)),
            "writer options" => TabularBatchDestination.ForLocated(writer, null!),
            "write" => TabularBatchDestination.ForLocated<Article>(write: null!, options: Batches(1)),
            _ => TabularBatchDestination.ForLocated<Article>((_, _) => Task.CompletedTask, null!),
        });

        // Assert
        Assert.Equal(
            expected,
            Assert.IsType<ArgumentNullException>(exception)
                .ParamName);
    }
}
