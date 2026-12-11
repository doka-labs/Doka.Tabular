using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>
/// Failures of an import outside the values: an input that cannot be opened or read, a header record that cannot be
/// read, cancellations before the first record, and source keys that are incomplete or of types the map does not
/// import.
/// </summary>
public sealed class ImportFailureTests
{
    private static readonly TabularMap<Pair> s_map = TabularMap
        .For<Pair>()
        .Column(x => x.Name, index: 0, configure: c => c.Header("Name"))
        .Column(x => x.Count, index: 1, configure: c => c.Header("Count"))
        .Build();

    [Fact]
    public async Task ImportAsync_PathOfAMissingFile_IsATechnicalReadErrorWithoutRows()
    {
        // Arrange
        var directory = Directory.CreateTempSubdirectory("tabular-tests-")
            .FullName;

        try
        {
            // Act
            var report = await CsvInstance.ImportAsync(Path.Combine(directory, "missing.csv"), s_map, Token);

            // Assert
            Assert.Equal(ReportStatus.Failed, report.Status);
            Assert.Equal(
                (TabularErrorCodes.Io.Failed, TabularErrorKind.Technical),
                (report.FatalError?.Code, report.FatalError!.Kind));

            Assert.Equal(0, report.RowsRead);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ImportAsync_PathOfADirectory_IsATechnicalReadErrorWithoutRows()
    {
        // Arrange
        var directory = Directory.CreateTempSubdirectory("tabular-tests-")
            .FullName;

        try
        {
            // Act
            var report = await CsvInstance.ImportAsync(directory, s_map, Token);

            // Assert
            Assert.Equal(
                (TabularErrorCodes.Io.Failed, TabularErrorKind.Technical),
                (report.FatalError?.Code, report.FatalError!.Kind));

            Assert.Equal(0, report.RowsRead);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData(nameof(IOException))]
    [InlineData(nameof(UnauthorizedAccessException))]
    [InlineData(nameof(NotSupportedException))]
    [InlineData(nameof(ObjectDisposedException))]
    public async Task ImportAsync_InputThatFailsWhileReading_IsATechnicalReadError(
        string failure
    )
    {
        // Arrange
        var input = new FailingInput(failure);

        // Act
        var report = await CsvInstance.ImportAsync(input, s_map, Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Equal(
            (TabularErrorCodes.Io.Failed, TabularErrorKind.Technical),
            (report.FatalError?.Code, report.FatalError!.Kind));
    }

    [Theory]
    [InlineData("Na\"me,Count\na,1")]
    [InlineData("\"Name,Count\na,1")]
    public async Task ImportAsync_HeaderRecordThatCannotBeRead_EndsTheImportBeforeTheFirstRecord(
        string csv
    )
    {
        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8(csv), s_map, ByHeader(), Token);

        // Assert
        Assert.Equal((ReportStatus.Failed, false), (report.Status, report.IsComplete));
        Assert.Equal(
            (TabularErrorCodes.Parsing.InvalidSyntax, 1L),
            (report.FatalError?.Code, report.FatalError!.Location.RowNumber!.Value));

        Assert.Empty(report.Items!);
    }

    [Fact]
    public async Task ImportAsync_HeaderNormalizationThatCancelsTheCall_IsACanceledReport()
    {
        // Arrange
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var options = ByHeader() with { NormalizeHeader = CancelAndThrow(cancellation) };

        // Act
        var report = await CsvInstance.ImportAsync(
            TestInput.Utf8("Name,Count\na,1"),
            s_map,
            options,
            cancellation.Token);

        // Assert
        Assert.Equal(ReportStatus.Canceled, report.Status);
        Assert.Null(report.FatalError);
        Assert.Empty(report.Items!);
    }

    [Fact]
    public async Task ImportAsync_HeaderNormalizationThatThrowsAnUnrequestedCancellation_IsATechnicalError()
    {
        // Arrange
        var options = ByHeader() with { NormalizeHeader = _ => throw new OperationCanceledException() };

        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8("Name,Count\na,1"), s_map, options, Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Equal(TabularErrorKind.Technical, report.FatalError?.Kind);
        Assert.Empty(report.Items!);
    }

    [Fact]
    public async Task ImportAsync_SourceKeyOfATypeTheMapDoesNotImport_IsAConfigurationError()
    {
        // Arrange
        var foreign = TabularMap
            .For<Keyed>()
            .Column(x => x.Number, index: 0)
            .Column(x => x.Text, index: 1)
            .Build()
            .Key(x => x.Number);

        // Act
        var report = await CsvInstance.ImportAsync(
            TestInput.Utf8("a,1"),
            s_map,
            new CsvImportOptions { SourceKey = foreign },
            Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Configuration.Invalid, error.Code);
        Assert.Contains(nameof(Keyed), error.Message, StringComparison.Ordinal);
        Assert.Equal(0, report.RowsRead);
    }

    [Fact]
    public async Task ImportAsync_SourceKeyWithAnEmptyPart_RejectsThatRowAsIncomplete()
    {
        // Arrange
        var map = TabularMap
            .For<Keyed>()
            .Column(x => x.Number, index: 0)
            .Column(x => x.Text, index: 1)
            .Build();

        var options = new CsvImportOptions
        {
            Strategy = ImportStrategy.Partial,
            SourceKey = map.Key(x => x.Number),
        };

        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8("1,a\n,b\n3,c"), map, options, Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(
            (TabularErrorCodes.Key.Incomplete, 2L, 2L),
            (error.Code, error.Location.RowNumber!.Value, error.Location.RecordNumber!.Value));

        Assert.Equal(nameof(Keyed.Number), error.Location.PropertyPath?.Value);
        Assert.Equal([new Keyed(1, "a"), new Keyed(3, "c")], report.Items);
    }

    [Fact]
    public async Task ImportAsync_SourceKeyWithEveryPartSet_KeepsTheRows()
    {
        // Arrange
        var map = TabularMap
            .For<Keyed>()
            .Column(x => x.Number, index: 0)
            .Column(x => x.Text, index: 1)
            .Build();

        var options = new CsvImportOptions
        {
            Strategy = ImportStrategy.Partial,
            SourceKey = map.Key(x => x.Number),
        };

        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8("1,a\n2,b\n3,c"), map, options, Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Keyed(1, "a"), new Keyed(2, "b"), new Keyed(3, "c")], report.Items);
    }

    [Fact]
    public async Task ImportAsync_CancellationWhileTheContentIsChecked_IsCanceledBeforeTheFirstRecord()
    {
        // Arrange
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var input = new CancelAtEndInput("a,1\nb,2"u8.ToArray(), cancellation);

        // Act
        var report = await CsvInstance.ImportAsync(input, s_map, cancellation.Token);

        // Assert
        Assert.Equal((ReportStatus.Canceled, 0L), (report.Status, report.RowsRead));
        Assert.Empty(report.Items!);
    }

    [Fact]
    public async Task ImportAsync_InputThatEndsWithinTheContentCheck_IsReadCompletely()
    {
        // Arrange
        var input = new CancelAtEndInput("a,1\nb,2"u8.ToArray(), null);

        // Act
        var report = await CsvInstance.ImportAsync(input, s_map, Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Pair("a", 1), new Pair("b", 2)], report.Items);
    }

    private static CsvImportOptions ByHeader() => new() { Binding = ColumnBinding.ByHeaderName };

    private static Func<string, string> CancelAndThrow(
        CancellationTokenSource cancellation
    ) => _ =>
    {
        cancellation.Cancel();

        throw new OperationCanceledException(cancellation.Token);
    };

    private sealed record Pair(
        string Name,
        int Count
    );

    private sealed record Keyed(
        int? Number,
        string Text
    );

    /// <summary>
    /// A forward-only input shorter than the content check; it cancels the call when the check reads its end, so
    /// the cancellation arrives after the input was opened and before the first record.
    /// </summary>
    private sealed class CancelAtEndInput : Stream
    {
        private readonly CancellationTokenSource? _cancellation;
        private readonly byte[] _content;
        private int _position;

        public CancelAtEndInput(
            byte[] content,
            CancellationTokenSource? cancellation
        )
        {
            _content = content;
            _cancellation = cancellation;
        }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush() { }

        public override int Read(
            byte[] buffer,
            int offset,
            int count
        ) => Read(buffer.AsSpan(offset, count));

        public override int Read(
            Span<byte> buffer
        )
        {
            var count = Math.Min(buffer.Length, _content.Length - _position);
            _content
                .AsSpan(_position, count)
                .CopyTo(buffer);

            _position += count;
            if (count == 0)
            {
                _cancellation?.Cancel();
            }

            return count;
        }

        // WHY: The read ignores the token like a source that cannot be interrupted, so only the import sees it.
        public override ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default
        ) => ValueTask.FromResult(Read(buffer.Span));

        public override long Seek(
            long offset,
            SeekOrigin origin
        ) => throw new NotSupportedException();

        public override void SetLength(
            long value
        ) => throw new NotSupportedException();

        public override void Write(
            byte[] buffer,
            int offset,
            int count
        ) => throw new NotSupportedException();
    }

    /// <summary>A forward-only input that fails on its first read with the named exception.</summary>
    private sealed class FailingInput : Stream
    {
        private readonly string _failure;

        public FailingInput(
            string failure
        )
        {
            _failure = failure;
        }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush() { }

        public override int Read(
            byte[] buffer,
            int offset,
            int count
        ) => throw Failure();

        public override ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default
        ) => ValueTask.FromException<int>(Failure());

        public override long Seek(
            long offset,
            SeekOrigin origin
        ) => throw new NotSupportedException();

        public override void SetLength(
            long value
        ) => throw new NotSupportedException();

        public override void Write(
            byte[] buffer,
            int offset,
            int count
        ) => throw new NotSupportedException();

        private Exception Failure() => _failure switch
        {
            nameof(IOException) => new IOException("read failure"),
            nameof(UnauthorizedAccessException) => new UnauthorizedAccessException("read failure"),
            nameof(NotSupportedException) => new NotSupportedException("read failure"),
            nameof(ObjectDisposedException) => new ObjectDisposedException("input"),
            _ => throw new ArgumentOutOfRangeException(nameof(_failure), _failure, "The failure is not known."),
        };
    }
}
