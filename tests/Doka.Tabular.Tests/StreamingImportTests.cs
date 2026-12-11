namespace Doka.Tabular.Tests;

/// <summary>
/// An import into a write target reads the table while the target writes, without holding its rows: a partial import
/// without source key reads once and passes each row on as it is read; a strict import or one with a source key first
/// checks every record, then reads the table again and passes only the released rows. The map logs each conversion
/// and the target logs each written row, so the order shows how the table was read.
/// </summary>
public sealed partial class StreamingImportTests
{
    private readonly List<string> _log = [];
    private readonly TabularMap<Line> _map;

    public StreamingImportTests()
    {
        _map = LoggingMap(_log);
    }

    public static TheoryData<TabularType> Types => TestFiles.Types;

    [Theory]
    [MemberData(nameof(Types))]
    public async Task ImportAsync_PartialWithoutSourceKey_WritesEachRowBeforeTheNextIsRead(
        TabularType type
    )
    {
        // Arrange
        var destination = Destination();

        // Act
        var report = await ImportAsync(type, Rows("a", "b", "c"), destination, Options(ImportStrategy.Partial));

        // Assert
        Assert.Equal(["read a", "write a", "read b", "write b", "read c", "write c"], _log);
        Assert.Equal((ReportStatus.Succeeded, 3L, 3L), (report.Status, report.RowsRead, report.RowsImported));
    }

    [Theory]
    [MemberData(nameof(Types))]
    public async Task ImportAsync_PartialWithSourceKey_ChecksEveryRecordBeforeTheFirstWrite(
        TabularType type
    )
    {
        // Arrange
        var destination = Destination();
        var options = Options(ImportStrategy.Partial) with { SourceKey = _map.Key(x => x.Text) };

        // Act
        var report = await ImportAsync(type, Rows("a", "b"), destination, options);

        // Assert
        Assert.Equal(["read a", "read b", "read a", "write a", "read b", "write b"], _log);
        Assert.Equal((ReportStatus.Succeeded, 2L, 2L), (report.Status, report.RowsRead, report.RowsImported));
    }

    [Theory]
    [MemberData(nameof(Types))]
    public async Task ImportAsync_StrictWithoutErrors_ChecksEveryRecordBeforeTheFirstWrite(
        TabularType type
    )
    {
        // Arrange
        var destination = Destination();

        // Act
        var report = await ImportAsync(type, Rows("a", "b"), destination, Options(ImportStrategy.Strict));

        // Assert
        Assert.Equal(["read a", "read b", "read a", "write a", "read b", "write b"], _log);
        Assert.Equal((ReportStatus.Succeeded, 2L, 2L), (report.Status, report.RowsRead, report.RowsImported));
    }

    [Theory]
    [MemberData(nameof(Types))]
    public async Task ImportAsync_StrictWithAnInvalidRow_ReadsEachRecordOnceAndWritesNothing(
        TabularType type
    )
    {
        // Arrange
        var destination = Destination();

        // Act
        var report = await ImportAsync(type, Rows("a", "bad", "c"), destination, Options(ImportStrategy.Strict));

        // Assert
        Assert.Equal(["read a", "read bad", "read c"], _log);
        Assert.Equal(
            (ReportStatus.Failed, 3L, 0L, 1L),
            (report.Status, report.RowsRead, report.RowsImported, report.RowsRejected));

        Assert.Empty(destination.Ends);
    }

    [Theory]
    [MemberData(nameof(Types))]
    public async Task ImportAsync_PartialWithDuplicateKeys_SecondPassSkipsEveryRejectedRecord(
        TabularType type
    )
    {
        // Arrange
        var destination = Destination();
        var options = Options(ImportStrategy.Partial) with { SourceKey = _map.Key(x => x.Text) };

        // Act
        var report = await ImportAsync(type, Rows("a", "bad", "b", "a", "c"), destination, options);

        // Assert
        Assert.Equal(
            ["read a", "read bad", "read b", "read a", "read c", "read b", "write b", "read c", "write c"],
            _log);

        Assert.Equal([new Line("b"), new Line("c")], destination.Written);
        Assert.Equal(
            [TabularErrorCodes.Validation.Failed, TabularErrorCodes.Key.Duplicate, TabularErrorCodes.Key.Duplicate],
            report.Errors.Select(error => error.Code));

        Assert.Equal((5L, 2L, 3L), (report.RowsRead, report.RowsImported, report.RowsRejected));
    }

    [Fact]
    public async Task ImportAsync_ForwardOnlyInputWithSourceKey_ReadsTheSecondPassFromTheBufferedCopy()
    {
        // Arrange
        var destination = Destination();
        var options = new CsvImportOptions
        {
            Strategy = ImportStrategy.Partial,
            SourceKey = _map.Key(x => x.Text),
        };

        // Act
        var report = await TestFiles.CsvInstance.ImportAsync(
            new ForwardOnlyStream(TestInput.Utf8("a\nb")),
            _map,
            destination,
            options,
            TestFiles.Token);

        // Assert
        Assert.Equal(["read a", "read b", "read a", "write a", "read b", "write b"], _log);
        Assert.Equal([new Line("a"), new Line("b")], destination.Written);
        Assert.Equal(ReportStatus.Succeeded, report.Status);
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, 1_000_000L)]
    public async Task ImportAsync_ForwardOnlyInputWhoseCopyIsLimited_ReadsTheTableIntoMemoryOnce(
        bool allowSpill,
        long? maxTemporaryBytes
    )
    {
        // Arrange
        var destination = Destination();
        var format = new CsvFormat(
            new CsvFormatOptions
            {
                AllowSpill = allowSpill,
                MaxTemporaryBytes = maxTemporaryBytes,
            });

        // Act
        var report = await format.ImportAsync(
            new ForwardOnlyStream(TestInput.Utf8("a\nb")),
            _map,
            destination,
            new CsvImportOptions { Strategy = ImportStrategy.Strict },
            TestFiles.Token);

        // Assert
        Assert.Equal(["read a", "read b", "write a", "write b"], _log);
        Assert.Equal((ReportStatus.Succeeded, 2L), (report.Status, report.RowsImported));
    }

    private static TabularImportOptions Options(
        ImportStrategy strategy
    ) => new() { Strategy = strategy };

    private static object?[][] Rows(
        params string[] texts
    ) => [.. texts.Select(text => new object?[] { text })];

    private Task<ImportReport<Line>> ImportAsync(
        TabularType type,
        object?[][] rows,
        StreamingDestination<Line> destination,
        TabularImportOptions options
    ) => TestFiles.Import.ImportAsync(TestFiles.Create(type, rows), type, _map, destination, options, TestFiles.Token);

    private StreamingDestination<Line> Destination() => new(_log, line => line.Text);

    /// <summary>A map whose rule logs every value it checks and rejects the value <c>bad</c>.</summary>
    private static TabularMap<Line> LoggingMap(
        List<string> log
    ) => TabularMap
        .For<Line>()
        .Column(
            x => x.Text,
            index: 0,
            configure: column => column.Validate(text =>
            {
                log.Add($"read {text}");

                return text != "bad";
            }))
        .Build();

    private sealed record Line(string Text);
}
