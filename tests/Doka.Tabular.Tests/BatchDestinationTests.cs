using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>
/// Imports into an application-defined batch writer: batch sizes, the delegate and the interface form, completion
/// per strategy, rows the writer rejects, failures and cancellation of the writer, row maps, and workbook sheets.
/// </summary>
public sealed partial class BatchDestinationTests
{
    private static readonly TabularMap<Article> s_map = TabularMap
        .For<Article>()
        .Column(x => x.Number, index: 0)
        .Column(x => x.Stock, index: 1)
        .Build();

    private static readonly TabularErrorCode s_locked = TabularErrorCode.Create("app.article.locked");

    private static TabularImportOptions Partial => new() { Strategy = ImportStrategy.Partial };

    private static TabularBatchOptions Batches(
        int size
    ) => new() { BatchSize = size };

    private static object?[][] Rows(
        int count
    ) =>
    [
        .. Enumerable
            .Range(1, count)
            .Select(number => new object?[] { $"A{number}", number }),
    ];

    private static Article[] Articles(
        params int[] numbers
    ) =>
    [
        .. numbers.Select(number => new Article($"A{number}", number)),
    ];

    private static Task<ImportReport<Article>> ImportAsync(
        TabularType type,
        object?[][] rows,
        TabularImportDestination<Article> destination,
        TabularImportOptions options
    ) => Import.ImportAsync(Create(type, rows), type, s_map, destination, options, Token);

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_WriterInPartialImport_CompletesEveryBatchAndCountsTheRows(
        TabularType type
    )
    {
        // Arrange
        var writer = new RecordingBatchWriter<Article>();

        // Act
        var report = await ImportAsync(type, Rows(5), TabularBatchDestination.For(writer, Batches(2)), Partial);

        // Assert
        Assert.Equal(["write 2", "complete", "write 2", "complete", "write 1", "complete"], writer.Calls);
        Assert.Equal(Articles(1, 2, 3, 4, 5), writer.Stored);
        Assert.Equal(
            (ReportStatus.Succeeded, true, 5L, 5L, 0L, 0L, 0L, 0L),
            (report.Status, report.IsComplete, report.RowsRead, report.RowsImported, report.RowsRejected,
                report.RowsSkipped, report.RowsPendingCommit, report.RowsUncertain));

        Assert.Null(report.Items);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_WriterInStrictImport_CompletesOnceAfterTheLastBatch(
        TabularType type
    )
    {
        // Arrange
        var writer = new RecordingBatchWriter<Article>();

        // Act
        var report = await ImportAsync(
            type,
            Rows(5),
            TabularBatchDestination.For(writer, Batches(2)),
            new TabularImportOptions());

        // Assert
        Assert.Equal(["write 2", "write 2", "write 1", "complete"], writer.Calls);
        Assert.Equal(Articles(1, 2, 3, 4, 5), writer.Stored);
        Assert.Equal((ReportStatus.Succeeded, 5L), (report.Status, report.RowsImported));
    }

    [Theory]
    [InlineData(1, new[] { 1, 1, 1 })]
    [InlineData(2, new[] { 2, 1 })]
    [InlineData(3, new[] { 3 })]
    [InlineData(10, new[] { 3 })]
    public async Task ImportAsync_DelegateWithBatchSize_PassesTheRowsInBatchesOfThatSize(
        int size,
        int[] expected
    )
    {
        // Arrange
        List<IReadOnlyList<Article>> batches = [];
        var destination = TabularBatchDestination.For<Article>(
            (batch, _) =>
            {
                batches.Add(batch);

                return Task.CompletedTask;
            },
            Batches(size));

        // Act
        var report = await ImportAsync(TabularType.Csv, Rows(3), destination, new TabularImportOptions());

        // Assert
        Assert.Equal(expected, batches.Select(batch => batch.Count));
        Assert.Equal(Articles(1, 2, 3), batches.SelectMany(batch => batch));
        Assert.Equal((ReportStatus.Succeeded, 3L), (report.Status, report.RowsImported));
    }

    [Fact]
    public async Task ImportAsync_DelegateDestination_ReceivesTheTokenOfTheCall()
    {
        // Arrange
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        List<CancellationToken> tokens = [];
        var destination = TabularBatchDestination.For<Article>(
            (_, cancellationToken) =>
            {
                tokens.Add(cancellationToken);

                return Task.CompletedTask;
            },
            Batches(2));

        // Act
        await Import.ImportAsync(
            Create(TabularType.Csv, Rows(1)),
            TabularType.Csv,
            s_map,
            destination,
            new TabularImportOptions(),
            cancellation.Token);

        // Assert
        Assert.Equal([cancellation.Token], tokens);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task ImportAsync_BatchSizeBelowOne_IsAConfigurationErrorWithoutWriting(
        int size
    )
    {
        // Arrange
        var writer = new RecordingBatchWriter<Article>();

        // Act
        var report = await ImportAsync(
            TabularType.Csv,
            Rows(2),
            TabularBatchDestination.For(writer, Batches(size)),
            Partial);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(
            (TabularErrorCodes.Configuration.Invalid, "BatchSize must be at least 1."),
            (error.Code, error.Message));

        Assert.Equal((ReportStatus.Failed, 0L, 0L), (report.Status, report.RowsRead, report.RowsImported));
        Assert.Empty(writer.Calls);
    }

    [Fact]
    public async Task ImportAsync_RowMapWithDestination_PassesTheRowsWithEveryRole()
    {
        // Arrange
        var rows = RowMap.Create();
        var number = rows.Add(
            TabularMap
                .For<Code>()
                .Column(x => x.Text, index: 0)
                .Build());

        var stock = rows.Add(
            TabularMap
                .For<Count>()
                .Column(x => x.Amount, index: 1)
                .Build());

        var map = rows.Build();
        var writer = new RecordingBatchWriter<TabularRow>();

        // Act
        var report = await Import.ImportAsync(
            Create(TabularType.Csv, Rows(3)),
            TabularType.Csv,
            map,
            TabularBatchDestination.For(writer, Batches(2)),
            new TabularImportOptions(),
            Token);

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 3L), (report.Status, report.RowsImported));
        Assert.Equal(
            [(new Code("A1"), new Count(1)), (new Code("A2"), new Count(2)), (new Code("A3"), new Count(3))],
            writer.Stored.Select(row => (row.Get(number), row.Get(stock))));
    }

    [Theory]
    [InlineData("writer", "writer")]
    [InlineData("writer options", "options")]
    [InlineData("write", "write")]
    [InlineData("write options", "options")]
    public void For_NullArgument_ThrowsNamingTheArgument(
        string argument,
        string expected
    )
    {
        // Arrange
        var writer = new RecordingBatchWriter<Article>();

        // Act
        var exception = Record.Exception(() => argument switch
        {
            "writer" => TabularBatchDestination.For<Article>(writer: null!, options: Batches(1)),
            "writer options" => TabularBatchDestination.For(writer, null!),
            "write" => TabularBatchDestination.For<Article>(write: null!, options: Batches(1)),
            _ => TabularBatchDestination.For<Article>((_, _) => Task.CompletedTask, null!),
        });

        // Assert
        Assert.Equal(
            expected,
            Assert.IsType<ArgumentNullException>(exception)
                .ParamName);
    }

    private sealed record Article(
        string Number,
        int Stock
    );

    private sealed record Code(string Text);

    private sealed record Count(int Amount);
}
