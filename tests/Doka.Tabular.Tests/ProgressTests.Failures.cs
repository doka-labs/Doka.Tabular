using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

public sealed partial class ProgressTests
{
    private static RecordingProgress ThrowingWhen(
        Func<TabularProgress, bool> condition
    ) => new()
    {
        OnReport = report =>
        {
            if (condition(report))
            {
                throw new InvalidOperationException("The progress bar is gone.");
            }
        },
    };

    private static RecordingProgress CancelingAtRow1000(
        CancellationTokenSource cancellation
    ) => new()
    {
        OnReport = report =>
        {
            if (report.RowsRead == 1000)
            {
                cancellation.Cancel();
            }
        },
    };

    private static RecordingProgress ThrowingTheCancellationAtRow1000(
        CancellationTokenSource cancellation
    ) => new()
    {
        OnReport = report =>
        {
            if (report is { Phase: TabularProgressPhase.Reading, RowsRead: 1000 })
            {
                cancellation.Cancel();
                cancellation.Token.ThrowIfCancellationRequested();
            }
        },
    };

    private static Task<ImportReport<Article>> ImportIntoBatchesAsync(
        TabularType type,
        int rows,
        RecordingBatchWriter<Article> writer,
        RecordingProgress progress,
        CancellationToken cancellationToken
    ) => Import.ImportAsync(
        Create(type, Rows(rows)),
        type,
        s_map,
        TabularBatchDestination.For(writer, new TabularBatchOptions { BatchSize = 2 }),
        new TabularImportOptions
        {
            Strategy = ImportStrategy.Partial,
            Progress = progress,
        },
        cancellationToken);

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_CallbackThrowsWhileReading_FailsWithCallbackFailedAndIsNotCalledAgain(
        TabularType type
    )
    {
        // Arrange
        var progress = ThrowingWhen(report => report.RowsRead == 1000);

        // Act
        var report = await ImportAsync(type, Rows(2500), new TabularImportOptions { Progress = progress });

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Callback.Failed, TabularErrorKind.Technical, false),
            (report.Status, report.FatalError?.Code, report.FatalError?.Kind, report.IsComplete));

        Assert.Equal([TabularProgressPhase.Reading, TabularProgressPhase.Reading], progress.Phases());
        Assert.Equal((1000L, 0L), (report.RowsRead, report.RowsImported));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_CallbackThrowsAfterABatch_KeepsTheCompletedBatchAndFailsAtTheNextRecord(
        TabularType type
    )
    {
        // Arrange
        var progress = ThrowingWhen(report => report.RowsWritten == 2);
        var writer = new RecordingBatchWriter<Article>();

        // Act
        var report = await ImportIntoBatchesAsync(type, 5, writer, progress, Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Callback.Failed, 2L, 0L),
            (report.Status, report.FatalError?.Code, report.RowsImported, report.RowsUncertain));

        Assert.Equal(["write 2", "complete"], writer.Calls);
        Assert.Equal(2, progress.Reports.Count);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_CallbackThrowsAfterTheLastBatch_FailsWithTheBatchesKept(
        TabularType type
    )
    {
        // Arrange
        var progress = ThrowingWhen(report => report.RowsWritten == 4);
        var writer = new RecordingBatchWriter<Article>();

        // Act
        var report = await ImportIntoBatchesAsync(type, 4, writer, progress, Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Callback.Failed, 4L, 4),
            (report.Status, report.FatalError?.Code, report.RowsImported, writer.Stored.Count));

        Assert.DoesNotContain(TabularProgressPhase.Completed, progress.Phases());
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_CallbackThrowsOnTheEnd_AddsTheErrorAndKeepsTheOutcome(
        TabularType type
    )
    {
        // Arrange
        var progress = ThrowingWhen(report => report.Phase == TabularProgressPhase.Completed);

        // Act
        var report = await ImportAsync(type, Rows(3), new TabularImportOptions { Progress = progress });

        // Assert
        Assert.Equal(
            (ReportStatus.Succeeded, null, 3L, 1L),
            (report.Status, report.FatalError, report.RowsImported, report.TotalErrorCount));

        Assert.Equal(
            TabularErrorCodes.Callback.Failed,
            Assert.Single(report.Errors)
                .Code);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_CallbackCancelsTheCall_EndsCanceledAndReportsTheEnd(
        TabularType type
    )
    {
        // Arrange
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var progress = CancelingAtRow1000(cancellation);

        // Act
        var report = await Import.ImportAsync(
            Create(type, Rows(2500)),
            type,
            s_map,
            new TabularImportOptions { Progress = progress },
            cancellation.Token);

        // Assert
        Assert.Equal((ReportStatus.Canceled, null), (report.Status, report.FatalError));
        Assert.Equal(
            [TabularProgressPhase.Reading, TabularProgressPhase.Reading, TabularProgressPhase.Completed],
            progress.Phases());

        Assert.Equal(
            (report.RowsRead, report.RowsRejected),
            (progress.Last()
                .RowsRead, progress.Last()
                .RowsRejected));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_CallbackThrowsTheCancellationOfTheCall_EndsCanceledWithoutError(
        TabularType type
    )
    {
        // Arrange
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var progress = ThrowingTheCancellationAtRow1000(cancellation);

        // Act
        var report = await Import.ImportAsync(
            Create(type, Rows(2500)),
            type,
            s_map,
            new TabularImportOptions { Progress = progress },
            cancellation.Token);

        // Assert
        Assert.Equal((ReportStatus.Canceled, null, 0L), (report.Status, report.FatalError, report.TotalErrorCount));
        Assert.Equal(
            TabularProgressPhase.Completed,
            progress.Last()
                .Phase);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_CallbackThrowsACancellationTheCallDidNotRequest_FailsWithCallbackFailed(
        TabularType type
    )
    {
        // Arrange
        var progress = new RecordingProgress
        {
            OnReport = report =>
            {
                if (report.RowsRead == 1000)
                {
                    throw new OperationCanceledException();
                }
            },
        };

        // Act
        var report = await ImportAsync(type, Rows(2500), new TabularImportOptions { Progress = progress });

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Callback.Failed),
            (report.Status, report.FatalError?.Code));
    }
}
