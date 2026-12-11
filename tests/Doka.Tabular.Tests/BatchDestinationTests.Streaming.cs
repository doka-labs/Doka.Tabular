using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

public sealed partial class BatchDestinationTests
{
    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_PartialIntoBatches_WritesEachBatchBeforeTheNextRowsAreRead(
        TabularType type
    )
    {
        // Arrange
        List<string> log = [];

        // Act
        var report = await Import.ImportAsync(
            Create(type, Rows(5)),
            type,
            LoggingMap(log, null),
            LoggingDestination(log),
            Partial,
            Token);

        // Assert
        Assert.Equal(["read A1", "read A2", "write 2", "read A3", "read A4", "write 2", "read A5", "write 1"], log);

        Assert.Equal((ReportStatus.Succeeded, 5L), (report.Status, report.RowsImported));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_StrictIntoBatches_ChecksEveryRecordBeforeTheFirstBatch(
        TabularType type
    )
    {
        // Arrange
        List<string> log = [];

        // Act
        var report = await Import.ImportAsync(
            Create(type, Rows(3)),
            type,
            LoggingMap(log, null),
            LoggingDestination(log),
            new TabularImportOptions { Strategy = ImportStrategy.Strict },
            Token);

        // Assert
        Assert.Equal(["read A1", "read A2", "read A3", "read A1", "read A2", "write 2", "read A3", "write 1"], log);

        Assert.Equal((ReportStatus.Succeeded, 3L), (report.Status, report.RowsImported));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_PartialCanceledWhileReading_KeepsTheBatchesWrittenBefore(
        TabularType type
    )
    {
        // Arrange
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        List<string> log = [];

        // Act
        var report = await Import.ImportAsync(
            Create(type, Rows(5)),
            type,
            LoggingMap(log, cancellation),
            LoggingDestination(log),
            Partial,
            cancellation.Token);

        // Assert
        Assert.Equal(["read A1", "read A2", "write 2", "read A3", "read A4", "write 2", "read A5"], log);
        Assert.Equal((ReportStatus.Canceled, 4L, 0L), (report.Status, report.RowsImported, report.RowsUncertain));
    }

    /// <summary>
    /// The article map whose rule logs every number it checks; it cancels <paramref name="cancellation" /> at A5.
    /// </summary>
    private static TabularMap<Article> LoggingMap(
        List<string> log,
        CancellationTokenSource? cancellation
    ) => TabularMap
        .For<Article>()
        .Column(
            x => x.Number,
            index: 0,
            configure: column => column.Validate(number =>
            {
                log.Add($"read {number}");
                if (number == "A5")
                {
                    cancellation?.Cancel();
                }

                return true;
            }))
        .Column(x => x.Stock, index: 1)
        .Build();

    /// <summary>A function destination with batches of two that logs the size of every batch it writes.</summary>
    private static TabularImportDestination<Article> LoggingDestination(
        List<string> log
    ) => TabularBatchDestination.For<Article>(
        (batch, _) =>
        {
            log.Add($"write {batch.Count}");

            return Task.CompletedTask;
        },
        Batches(2));
}
