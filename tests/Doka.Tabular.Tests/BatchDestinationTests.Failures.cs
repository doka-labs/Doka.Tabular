using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

public sealed partial class BatchDestinationTests
{
    [Fact]
    public async Task ImportAsync_UncertainBatchInPartialImport_KeepsTheCompletedBatchAndCountsTheRestUncertain()
    {
        // Arrange
        var writer = new RecordingBatchWriter<Article>
        {
            Answer = number => number == 2
                ? TabularBatchResult.Uncertain
                : TabularBatchResult.Written,
        };

        // Act
        var report = await ImportAsync(
            TabularType.Csv,
            Rows(6),
            TabularBatchDestination.For(writer, Batches(2)),
            Partial);

        // Assert
        Assert.Equal(["write 2", "complete", "write 2"], writer.Calls);
        Assert.Equal(
            (ReportStatus.Failed, 2L, 2L, TabularErrorCodes.Persistence.CommitUnknown),
            (report.Status, report.RowsImported, report.RowsUncertain, report.FatalError?.Code));
    }

    [Fact]
    public async Task ImportAsync_UncertainBatchInStrictImport_CountsEveryOpenRowUncertainWithoutAbandoning()
    {
        // Arrange
        var writer = new RecordingBatchWriter<Article>
        {
            Answer = number => number == 2
                ? TabularBatchResult.Uncertain
                : TabularBatchResult.Written,
        };

        // Act
        var report = await ImportAsync(
            TabularType.Csv,
            Rows(6),
            TabularBatchDestination.For(writer, Batches(2)),
            new TabularImportOptions());

        // Assert
        Assert.Equal(["write 2", "write 2"], writer.Calls);
        Assert.Equal(
            (ReportStatus.Failed, 0L, 4L, TabularErrorCodes.Persistence.CommitUnknown),
            (report.Status, report.RowsImported, report.RowsUncertain, report.FatalError?.Code));
    }

    [Theory]
    [InlineData(ImportStrategy.Partial, new[] { "write 2", "complete" }, 2L)]
    [InlineData(ImportStrategy.Strict, new[] { "write 2", "write 2", "complete" }, 4L)]
    public async Task ImportAsync_CompletionFails_CountsTheOpenRowsUncertainAndEndsTheRun(
        ImportStrategy strategy,
        string[] calls,
        long uncertain
    )
    {
        // Arrange
        var writer = new RecordingBatchWriter<Article> { FailCompletion = true };

        // Act
        var report = await ImportAsync(
            TabularType.Csv,
            Rows(4),
            TabularBatchDestination.For(writer, Batches(2)),
            new TabularImportOptions { Strategy = strategy });

        // Assert
        Assert.Equal(calls, writer.Calls);
        Assert.Equal(
            (ReportStatus.Failed, 0L, uncertain, TabularErrorCodes.Persistence.CommitUnknown),
            (report.Status, report.RowsImported, report.RowsUncertain, report.FatalError?.Code));
    }

    [Theory]
    [InlineData(ImportStrategy.Partial, new[] { "write 2", "complete", "write 2", "abandon" }, 2L)]
    [InlineData(ImportStrategy.Strict, new[] { "write 2", "write 2", "abandon" }, 0L)]
    public async Task ImportAsync_WriterThrows_AbandonsTheOpenRowsAndEndsTheRunTechnically(
        ImportStrategy strategy,
        string[] calls,
        long imported
    )
    {
        // Arrange
        var writer = new RecordingBatchWriter<Article> { FailingBatch = 2 };

        // Act
        var report = await ImportAsync(
            TabularType.Csv,
            Rows(6),
            TabularBatchDestination.For(writer, Batches(2)),
            new TabularImportOptions { Strategy = strategy });

        // Assert
        Assert.Equal(calls, writer.Calls);
        Assert.Equal(Articles([.. Enumerable.Range(1, (int)imported)]), writer.Stored);
        Assert.Equal(
            (ReportStatus.Failed, imported, 0L, TabularErrorCodes.Callback.Failed, TabularErrorKind.Technical),
            (report.Status, report.RowsImported, report.RowsUncertain, report.FatalError?.Code,
                report.FatalError?.Kind));
    }

    [Fact]
    public async Task ImportAsync_AbandonmentFailsAfterTheWriterThrew_KeepsTheWriterErrorAndCountsTheBatchUncertain()
    {
        // Arrange
        var writer = new RecordingBatchWriter<Article>
        {
            FailingBatch = 1,
            FailAbandonment = true,
        };

        // Act
        var report = await ImportAsync(
            TabularType.Csv,
            Rows(2),
            TabularBatchDestination.For(writer, Batches(2)),
            Partial);

        // Assert
        Assert.Equal(["write 2", "abandon"], writer.Calls);
        Assert.Equal(
            (0L, 2L, TabularErrorCodes.Callback.Failed),
            (report.RowsImported, report.RowsUncertain, report.FatalError?.Code));
    }

    [Fact]
    public async Task ImportAsync_AbandonmentFailsAfterAStrictRejection_EndsWithAnUnknownRollback()
    {
        // Arrange
        var writer = new RecordingBatchWriter<Article>
        {
            Answer = number => number == 1
                ? TabularBatchResult.Rejected([new TabularBatchRejection(0, s_locked)])
                : TabularBatchResult.Written,
            FailAbandonment = true,
        };

        // Act
        var report = await ImportAsync(
            TabularType.Csv,
            Rows(4),
            TabularBatchDestination.For(writer, Batches(2)),
            new TabularImportOptions());

        // Assert
        Assert.Equal(["write 2", "write 2", "abandon"], writer.Calls);
        Assert.Equal(
            (ReportStatus.Failed, 0L, 1L, 3L, TabularErrorCodes.Persistence.RollbackUnknown),
            (report.Status, report.RowsImported, report.RowsRejected, report.RowsUncertain, report.FatalError?.Code));
    }

    [Theory]
    [InlineData("outside")]
    [InlineData("twice")]
    [InlineData("none")]
    public async Task ImportAsync_InvalidWriterResult_IsAnInvalidResultThatAbandonsTheBatch(
        string answer
    )
    {
        // Arrange
        var writer = new RecordingBatchWriter<Article>
        {
            Answer = _ => answer switch
            {
                "outside" => TabularBatchResult.Rejected([new TabularBatchRejection(2, s_locked)]),
                "twice" => TabularBatchResult.Rejected(
                    [new TabularBatchRejection(0, s_locked), new TabularBatchRejection(0, s_locked)]),
                _ => null,
            },
        };

        // Act
        var report = await ImportAsync(
            TabularType.Csv,
            Rows(2),
            TabularBatchDestination.For(writer, Batches(2)),
            Partial);

        // Assert
        Assert.Equal(["write 2", "abandon"], writer.Calls);
        Assert.Equal([TabularErrorCodes.Callback.InvalidResult], report.Errors.Select(error => error.Code));
        Assert.Equal(
            (ReportStatus.Failed, 0L, 0L, TabularErrorCodes.Callback.InvalidResult),
            (report.Status, report.RowsImported, report.RowsRejected, report.FatalError?.Code));
    }

    [Theory]
    [InlineData(ImportStrategy.Partial, new[] { "write 2", "complete", "write 2", "abandon" }, 2L)]
    [InlineData(ImportStrategy.Strict, new[] { "write 2", "write 2", "abandon" }, 0L)]
    public async Task ImportAsync_CanceledWhileWriting_AbandonsTheOpenRowsWithoutAnError(
        ImportStrategy strategy,
        string[] calls,
        long imported
    )
    {
        // Arrange
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var writer = new RecordingBatchWriter<Article>
        {
            CancelingBatch = 2,
            Cancellation = cancellation,
        };

        // Act
        var report = await Import.ImportAsync(
            Create(TabularType.Csv, Rows(6)),
            TabularType.Csv,
            s_map,
            TabularBatchDestination.For(writer, Batches(2)),
            new TabularImportOptions { Strategy = strategy },
            cancellation.Token);

        // Assert
        Assert.Equal(calls, writer.Calls);
        Assert.Equal(
            (ReportStatus.Canceled, imported, 0L, (TabularError?)null),
            (report.Status, report.RowsImported, report.RowsUncertain, report.FatalError));
    }

    [Theory]
    [InlineData(ImportStrategy.Partial)]
    [InlineData(ImportStrategy.Strict)]
    public async Task ImportAsync_DelegateThrows_KeepsTheWrittenBatchesAndCountsTheFailedOneUncertain(
        ImportStrategy strategy
    )
    {
        // Arrange
        var calls = 0;
        var destination = TabularBatchDestination.For<Article>(
            (_, _) => ++calls == 2
                ? throw new InvalidOperationException("The store is offline.")
                : Task.CompletedTask,
            Batches(2));

        // Act
        var report = await ImportAsync(
            TabularType.Csv,
            Rows(6),
            destination,
            new TabularImportOptions { Strategy = strategy });

        // Assert
        Assert.Equal(2, calls);
        Assert.Equal(
            (ReportStatus.Failed, 2L, 2L, TabularErrorCodes.Callback.Failed),
            (report.Status, report.RowsImported, report.RowsUncertain, report.FatalError?.Code));
    }

    [Fact]
    public async Task ImportAsync_DelegateCanceled_IsCanceledWithTheBatchUncertain()
    {
        // Arrange
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var destination = TabularBatchDestination.For(CancelingSecondBatch(cancellation), Batches(2));

        // Act
        var report = await Import.ImportAsync(
            Create(TabularType.Csv, Rows(6)),
            TabularType.Csv,
            s_map,
            destination,
            Partial,
            cancellation.Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Canceled, 2L, 2L, (TabularError?)null),
            (report.Status, report.RowsImported, report.RowsUncertain, report.FatalError));
    }

    [Fact]
    public async Task ImportAsync_DelegateWithoutFailure_ReportsNoUncertainRow()
    {
        // Arrange
        var destination = TabularBatchDestination.For<Article>((_, _) => Task.CompletedTask, Batches(2));

        // Act
        var report = await ImportAsync(TabularType.Csv, Rows(6), destination, Partial);

        // Assert
        Assert.Equal(
            (ReportStatus.Succeeded, 6L, 0L, (TabularError?)null),
            (report.Status, report.RowsImported, report.RowsUncertain, report.FatalError));
    }

    /// <summary>Writes batches; the second one cancels the call and observes the cancellation.</summary>
    private static Func<IReadOnlyList<Article>, CancellationToken, Task> CancelingSecondBatch(
        CancellationTokenSource cancellation
    )
    {
        var calls = 0;

        return async (_, cancellationToken) =>
        {
            if (++calls == 2)
            {
                await cancellation.CancelAsync();
                cancellationToken.ThrowIfCancellationRequested();
            }
        };
    }
}
