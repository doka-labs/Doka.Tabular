using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>
/// Progress reports of imports and exports: the phases in order, intermediate reports every 1000 records and after
/// each completed batch, counters that never decrease, a final report equal to the report counters, the byte
/// counters of the input, the precedence of the options, and the handling of a throwing or canceling callback.
/// </summary>
public sealed partial class ProgressTests
{
    private static readonly TabularMap<Article> s_map = TabularMap
        .For<Article>()
        .Column(x => x.Number, index: 0)
        .Column(x => x.Stock, index: 1)
        .Build();

    private static object?[][] Rows(
        int count
    ) =>
    [
        .. Enumerable
            .Range(1, count)
            .Select(number => new object?[] { $"A{number}", number }),
    ];

    /// <summary>Rows whose every tenth stock is not a number, so that a tenth of the records is rejected.</summary>
    private static object?[][] RowsWithErrors(
        int count
    ) =>
    [
        .. Enumerable
            .Range(1, count)
            .Select(number => new object?[]
            {
                $"A{number}",
                number % 10 == 0
                    ? "x"
                    : number,
            }),
    ];

    private static Task<ImportReport<Article>> ImportAsync(
        TabularType type,
        object?[][] rows,
        TabularImportOptions options
    ) => Import.ImportAsync(Create(type, rows), type, s_map, options, Token);

    private static void AssertNeverDecreasing(
        List<TabularProgress> reports
    )
    {
        for (var index = 1; index < reports.Count; index++)
        {
            Assert.True(reports[index].RowsRead >= reports[index - 1].RowsRead, $"RowsRead at report {index}");
            Assert.True(
                reports[index].RowsRejected >= reports[index - 1].RowsRejected,
                $"RowsRejected at report {index}");

            Assert.True(reports[index].RowsWritten >= reports[index - 1].RowsWritten, $"RowsWritten at report {index}");
        }
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_WithoutTargetAndMoreThanTheInterval_ReportsReadingEveryThousandRecordsAndCompleted(
        TabularType type
    )
    {
        // Arrange
        var progress = new RecordingProgress();

        // Act
        var report = await ImportAsync(type, Rows(2500), new TabularImportOptions { Progress = progress });

        // Assert
        Assert.Equal(
            [
                TabularProgressPhase.Reading, TabularProgressPhase.Reading, TabularProgressPhase.Reading,
                TabularProgressPhase.Completed,
            ],
            progress.Phases());

        Assert.Equal([0L, 1000L, 2000L, 2500L], progress.Reports.Select(item => item.RowsRead));
        Assert.Equal([0L, 0L, 0L, 2500L], progress.Reports.Select(item => item.RowsWritten));
        Assert.Equal((ReportStatus.Succeeded, 2500L, 2500L), (report.Status, report.RowsRead, report.RowsImported));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_FewerRecordsThanTheInterval_ReportsOnlyThePhaseAndTheEnd(
        TabularType type
    )
    {
        // Arrange
        var progress = new RecordingProgress();

        // Act
        await ImportAsync(type, Rows(999), new TabularImportOptions { Progress = progress });

        // Assert
        Assert.Equal([TabularProgressPhase.Reading, TabularProgressPhase.Completed], progress.Phases());
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_PartialWithRejectedRecords_CountsNeverDecreaseAndTheEndEqualsTheReport(
        TabularType type
    )
    {
        // Arrange
        var progress = new RecordingProgress();

        // Act
        var report = await ImportAsync(
            type,
            RowsWithErrors(2500),
            new TabularImportOptions
            {
                Strategy = ImportStrategy.Partial,
                Progress = progress,
            });

        // Assert
        AssertNeverDecreasing(progress.Reports);
        Assert.Equal(100L, progress.Reports[1].RowsRejected);
        Assert.Equal(
            (TabularProgressPhase.Completed, report.RowsRead, report.RowsRejected, report.RowsImported, null),
            (progress.Last()
                .Phase, progress.Last()
                .RowsRead, progress.Last()
                .RowsRejected, progress.Last()
                .RowsWritten, progress.Last()
                .SheetName));

        Assert.Equal((2500L, 250L, 2250L), (report.RowsRead, report.RowsRejected, report.RowsImported));
    }

    [Fact]
    public async Task ImportAsync_CsvFromSeekableStream_ReportsTheBytesReadAndTheLength()
    {
        // Arrange
        var progress = new RecordingProgress();

        // WHY: The CSV reader buffers 32 KB ahead; 20,000 records are several buffers long.
        var input = CsvText(Rows(20000));

        // Act
        await CsvInstance.ImportAsync(input, s_map, new CsvImportOptions { Progress = progress }, Token);

        // Assert
        Assert.All(progress.Reports, item => Assert.Equal(input.Length, item.TotalBytes));
        Assert.Equal(
            input.Length,
            progress.Last()
                .BytesRead);

        Assert.InRange(progress.Reports[1].BytesRead!.Value, 1, input.Length / 2);
        Assert.Equal(
            progress
                .Reports
                .Select(item => item.BytesRead!.Value)
                .Order(),
            progress.Reports.Select(item => item.BytesRead!.Value));
    }

    [Fact]
    public async Task ImportAsync_CsvFromForwardOnlyStream_ReportsTheBytesReadWithoutLength()
    {
        // Arrange
        var progress = new RecordingProgress();
        var bytes = TestInput.AllBytes(CsvText(Rows(1500)));

        // Act
        await CsvInstance.ImportAsync(
            new ForwardOnlyStream(new MemoryStream(bytes)),
            s_map,
            new CsvImportOptions { Progress = progress },
            Token);

        // Assert
        Assert.All(progress.Reports, item => Assert.Null(item.TotalBytes));
        Assert.Equal(
            bytes.Length,
            progress.Last()
                .BytesRead);
    }

    [Fact]
    public async Task ImportAsync_Excel_ReportsTheLengthButNoBytesRead()
    {
        // Arrange
        var progress = new RecordingProgress();
        var input = Workbook(("Sheet1", Rows(1500)));

        // Act
        await ExcelInstance.Format.ImportAsync(input, s_map, new ExcelImportOptions { Progress = progress }, Token);

        // Assert
        Assert.All(
            progress.Reports,
            item => Assert.Equal(((long?)null, (long?)input.Length), (item.BytesRead, item.TotalBytes)));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_StrictIntoBatches_ReportsCheckingThenWritingThenCompleted(
        TabularType type
    )
    {
        // Arrange
        var progress = new RecordingProgress();
        var writer = new RecordingBatchWriter<Article>();

        // Act
        var report = await Import.ImportAsync(
            Create(type, Rows(1500)),
            type,
            s_map,
            TabularBatchDestination.For(writer, new TabularBatchOptions { BatchSize = 500 }),
            new TabularImportOptions { Progress = progress },
            Token);

        // Assert
        Assert.Equal(
            [
                TabularProgressPhase.Checking, TabularProgressPhase.Checking, TabularProgressPhase.Writing,
                TabularProgressPhase.Writing, TabularProgressPhase.Writing, TabularProgressPhase.Completed,
            ],
            progress.Phases());

        Assert.Equal([0L, 1000L, 1500L, 1500L, 1500L, 1500L], progress.Reports.Select(item => item.RowsRead));
        Assert.Equal([0L, 0L, 0L, 0L, 1500L, 1500L], progress.Reports.Select(item => item.RowsWritten));
        Assert.Equal((ReportStatus.Succeeded, 1500L), (report.Status, report.RowsImported));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_PartialIntoBatches_ReportsTheWrittenRowsAfterEachBatch(
        TabularType type
    )
    {
        // Arrange
        var progress = new RecordingProgress();
        var writer = new RecordingBatchWriter<Article>();

        // Act
        var report = await Import.ImportAsync(
            Create(type, Rows(5)),
            type,
            s_map,
            TabularBatchDestination.For(writer, new TabularBatchOptions { BatchSize = 2 }),
            new TabularImportOptions
            {
                Strategy = ImportStrategy.Partial,
                Progress = progress,
            },
            Token);

        // Assert
        Assert.Equal(
            [
                TabularProgressPhase.Writing, TabularProgressPhase.Writing, TabularProgressPhase.Writing,
                TabularProgressPhase.Writing, TabularProgressPhase.Completed,
            ],
            progress.Phases());

        Assert.Equal([0L, 2L, 4L, 5L, 5L], progress.Reports.Select(item => item.RowsWritten));
        Assert.Equal([0L, 2L, 4L, 5L, 5L], progress.Reports.Select(item => item.RowsRead));
        Assert.Equal((ReportStatus.Succeeded, 5L), (report.Status, report.RowsImported));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_PartialIntoBatchesWithRejectedRows_CountsTheRejectionsOfTheWriter(
        TabularType type
    )
    {
        // Arrange
        var progress = new RecordingProgress();
        var writer = new RecordingBatchWriter<Article>
        {
            Answer = _ => TabularBatchResult.Rejected(
                [new TabularBatchRejection(0, TabularErrorCode.Create("app.article.locked"))]),
        };

        // Act
        var report = await Import.ImportAsync(
            Create(type, Rows(4)),
            type,
            s_map,
            TabularBatchDestination.For(writer, new TabularBatchOptions { BatchSize = 2 }),
            new TabularImportOptions
            {
                Strategy = ImportStrategy.Partial,
                Progress = progress,
            },
            Token);

        // Assert
        Assert.Equal([0L, 1L, 2L, 2L], progress.Reports.Select(item => item.RowsRejected));
        Assert.Equal([0L, 1L, 2L, 2L], progress.Reports.Select(item => item.RowsWritten));
        Assert.Equal((2L, 2L), (report.RowsRejected, report.RowsImported));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_IntoMemoryBeforeTheTarget_ReportsReadingThenWriting(
        TabularType type
    )
    {
        // Arrange
        var progress = new RecordingProgress();
        var writer = new RecordingBatchWriter<Article>();

        // WHY: A forward-only CSV stream with a temporary-file budget cannot be read twice, so the strict import reads
        // the table into memory before the target receives it; Excel is buffered and read twice.
        var input = type == TabularType.Csv
            ? new ForwardOnlyStream(CsvText(Rows(3)))
            : (Stream)Create(type, Rows(3));

        var format = new CsvFormat(new CsvFormatOptions { MaxTemporaryBytes = 1_000_000 });

        // Act
        var report = await new TabularImport(format, ExcelInstance.Format).ImportAsync(
            input,
            type,
            s_map,
            TabularBatchDestination.For(writer, new TabularBatchOptions { BatchSize = 2 }),
            new TabularImportOptions { Progress = progress },
            Token);

        // Assert
        Assert.Equal(
            [
                type == TabularType.Csv
                    ? TabularProgressPhase.Reading
                    : TabularProgressPhase.Checking,
                TabularProgressPhase.Writing, TabularProgressPhase.Writing, TabularProgressPhase.Completed,
            ],
            progress.Phases());

        Assert.Equal(
            (ReportStatus.Succeeded, 3L, 3L),
            (report.Status, report.RowsImported, progress.Last()
                .RowsWritten));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_FailingConfiguration_ReportsOnlyTheEnd(
        TabularType type
    )
    {
        // Arrange
        var progress = new RecordingProgress();

        // Act
        var report = await ImportAsync(
            type,
            Rows(3),
            new TabularImportOptions
            {
                MaxErrorDetails = -1,
                Progress = progress,
            });

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Equal(
            (TabularProgressPhase.Completed, 0L, 0L, 0L),
            (Assert.Single(progress.Reports)
                .Phase, progress.Last()
                .RowsRead, progress.Last()
                .RowsRejected, progress.Last()
                .RowsWritten));
    }

    [Fact]
    public async Task ImportAsync_AfterACallWithProgress_ACallWithoutProgressReportsNothing()
    {
        // Arrange
        var progress = new RecordingProgress();
        await CsvInstance.ImportAsync(CsvText(Rows(3)), s_map, new CsvImportOptions { Progress = progress }, Token);
        var before = progress.Reports.Count;

        // Act
        var report = await CsvInstance.ImportAsync(CsvText(Rows(1500)), s_map, new CsvImportOptions(), Token);

        // Assert
        Assert.Equal((2, 2, 1500L), (before, progress.Reports.Count, report.RowsImported));
    }

    [Fact]
    public async Task ImportAsync_ProgressInTheCsvFormatDefaults_IsAConfigurationErrorAndReportsNothing()
    {
        // Arrange
        var progress = new RecordingProgress();
        var format = new CsvFormat(new CsvFormatOptions { Import = new CsvImportOptions { Progress = progress } });

        // Act
        var report = await format.ImportAsync(CsvText(Rows(3)), s_map, Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Configuration.Invalid, 0L),
            (report.Status, Assert.Single(report.Errors)
                .Code, report.RowsRead));

        Assert.Empty(progress.Reports);
    }

    [Fact]
    public async Task ExportAsync_ProgressInTheExcelFormatDefaults_IsAConfigurationErrorAndReportsNothing()
    {
        // Arrange
        var progress = new RecordingProgress();
        var format = new ExcelFormat(
            new ExcelFormatOptions { Export = new ExcelExportOptions { Progress = progress } });

        // Act
        var result = await format.ExportAsync([new Article("A1", 1)], s_map, Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Configuration.Invalid),
            (result.Report.Status, result.Report.FatalError?.Code));

        Assert.Empty(progress.Reports);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_ProgressInTheCommonAndTheInnerOptions_ReportsToTheInnerOne(
        TabularType type
    )
    {
        // Arrange
        var outer = new RecordingProgress();
        var inner = new RecordingProgress();

        // Act
        await ImportAsync(
            type,
            Rows(3),
            new TabularImportOptions
            {
                Progress = outer,
                Csv = new CsvImportOptions { Progress = inner },
                Excel = new ExcelImportOptions { Progress = inner },
            });

        // Assert
        Assert.Equal((0, 2), (outer.Reports.Count, inner.Reports.Count));
    }

    private sealed record Article(
        string Number,
        int Stock
    );
}
