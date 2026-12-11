namespace Doka.Tabular.Tests;

/// <summary>
/// How a table read while the target writes ends: a failure of the input or a cancellation stops the rows and tells
/// the target, which then commits none of its open rows; an error that only the second pass of a strict import finds
/// invalidates the rows passed so far.
/// </summary>
public sealed partial class StreamingImportTests
{
    [Fact]
    public async Task ImportAsync_InputFailingWhileTheTargetWrites_EndsTheTableAsFailedAndReportsTheReadError()
    {
        // Arrange
        var destination = Destination();

        // WHY: The last record ends only at the end of the input, so the failing read comes after every other row.
        var input = new LostConnectionStream(
            Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("a\n", 10_000)) + "b"));

        // Act
        var report = await TestFiles.CsvInstance.ImportAsync(
            input,
            _map,
            destination,
            new CsvImportOptions { Strategy = ImportStrategy.Partial },
            TestFiles.Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Io.Failed, 10_000L, 10_000),
            (report.Status, report.FatalError?.Code, report.RowsImported, destination.Written.Count));

        Assert.Equal([(true, false)], destination.Ends);
    }

    [Fact]
    public async Task ImportAsync_InputEndingWhileTheTargetWrites_EndsTheTableAsComplete()
    {
        // Arrange
        var destination = Destination();

        // Act
        var report = await TestFiles.CsvInstance.ImportAsync(
            new ForwardOnlyStream(TestInput.Utf8("a\nb\nc")),
            _map,
            destination,
            new CsvImportOptions { Strategy = ImportStrategy.Partial },
            TestFiles.Token);

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 3L), (report.Status, report.RowsImported));
        Assert.Equal([(false, false)], destination.Ends);
    }

    [Fact]
    public async Task ImportAsync_CanceledWhileTheTargetWrites_EndsTheTableAsCanceled()
    {
        // Arrange
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestFiles.Token);
        var destination = Destination();
        var map = CancelingAtB(cancellation);

        // Act
        var report = await TestFiles.CsvInstance.ImportAsync(
            TestInput.Utf8("a\nb\nc"),
            map,
            destination,
            new CsvImportOptions { Strategy = ImportStrategy.Partial },
            cancellation.Token);

        // Assert
        Assert.Equal((ReportStatus.Canceled, 2L), (report.Status, report.RowsRead));
        Assert.Equal([(false, true)], destination.Ends);
    }

    [Fact]
    public async Task ImportAsync_StrictSecondPassFindingAnErrorTheFirstDidNot_EndsTheTableAsFailed()
    {
        // Arrange
        var destination = Destination();
        var checks = 0;
        var map = TabularMap
            .For<Line>()
            .Column(x => x.Text, index: 0, configure: column => column.Validate(text => text != "b" || ++checks == 1))
            .Build();

        // Act
        var report = await TestFiles.CsvInstance.ImportAsync(
            TestInput.Utf8("a\nb\nc"),
            map,
            destination,
            new CsvImportOptions { Strategy = ImportStrategy.Strict },
            TestFiles.Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, 1L, TabularErrorCodes.Validation.Failed),
            (report.Status, report.RowsRejected, Assert.Single(report.Errors)
                .Code));

        Assert.Equal([(true, false)], destination.Ends);
    }

    [Fact]
    public async Task ImportAsync_StrictSecondPassFindingNoNewError_EndsTheTableAsComplete()
    {
        // Arrange
        var destination = Destination();

        // Act
        var report = await TestFiles.CsvInstance.ImportAsync(
            TestInput.Utf8("a\nb\nc"),
            _map,
            destination,
            new CsvImportOptions { Strategy = ImportStrategy.Strict },
            TestFiles.Token);

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 0L), (report.Status, report.RowsRejected));
        Assert.Equal([(false, false)], destination.Ends);
    }

    /// <summary>A forward-only stream that returns its bytes and then fails like a lost connection.</summary>
    /// <summary>A map whose validation of the text <c>b</c> cancels the call.</summary>
    private static TabularMap<Line> CancelingAtB(
        CancellationTokenSource cancellation
    ) => TabularMap
        .For<Line>()
        .Column(
            x => x.Text,
            index: 0,
            configure: column => column.Validate(text =>
            {
                if (text == "b")
                {
                    cancellation.Cancel();
                }

                return true;
            }))
        .Build();

    private sealed class LostConnectionStream : MemoryStream
    {
        public LostConnectionStream(
            byte[] content
        ) : base(content, writable: false) { }

        public override bool CanSeek => false;

        public override ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default
        ) => Position == Length
            ? throw new IOException("The connection was lost.")
            : base.ReadAsync(buffer, cancellationToken);
    }
}
