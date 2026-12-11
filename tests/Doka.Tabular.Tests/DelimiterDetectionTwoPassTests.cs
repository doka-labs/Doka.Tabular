namespace Doka.Tabular.Tests;

/// <summary>
/// A strict or keyed CSV import into a write target reads the input twice; the delimiter is detected once in the
/// first pass, and the second pass reads the same bytes with it. A counting input shows that the second pass reads
/// the file exactly once more than a single pass, without a second detection.
/// </summary>
public sealed class DelimiterDetectionTwoPassTests
{
    private const string Content = "a;1\nb;2\nc;3";

    private static readonly TabularMap<Pair> s_map = TabularMap
        .For<Pair>()
        .Column(x => x.Left, index: 0)
        .Column(x => x.Right, index: 1)
        .Build();

    public static TheoryData<string> Cases => ["strict", "keyed"];

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task ImportAsync_TwoPassesWithDetection_ReportsTheDelimiterAndDetectsOnce(
        string pass
    )
    {
        // Arrange
        var single = new CountingStream(Content);
        var twice = new CountingStream(Content);
        var options = pass == "strict"
            ? new CsvImportOptions
            {
                Strategy = ImportStrategy.Strict,
                DelimiterCandidates = [';', ','],
            }
            : new CsvImportOptions
            {
                Strategy = ImportStrategy.Partial,
                DelimiterCandidates = [';', ','],
                SourceKey = s_map.Key(x => x.Left),
            };

        var destination = new StreamingDestination<Pair>([], pair => pair.Left);

        // Act
        // WHY: A partial import without key reads the input in one pass with one detection; its byte count is the
        // measure the two-pass import is compared with, so both imports form one action.
        await TestFiles.CsvInstance.ImportAsync(
            single,
            s_map,
            new StreamingDestination<Pair>([], pair => pair.Left),
            new CsvImportOptions
            {
                Strategy = ImportStrategy.Partial,
                DelimiterCandidates = [';', ','],
            },
            TestFiles.Token);

        var report = await TestFiles.CsvInstance.ImportAsync(twice, s_map, destination, options, TestFiles.Token);

        // Assert
        Assert.Equal((ReportStatus.Succeeded, ';', 3L), (report.Status, report.CsvDelimiter, report.RowsImported));
        Assert.Equal([new Pair("a", 1), new Pair("b", 2), new Pair("c", 3)], destination.Written);
        Assert.Equal(single.BytesRead + Content.Length, twice.BytesRead);
    }

    private sealed record Pair(
        string Left,
        int Right
    );

    /// <summary>A seekable input that counts every byte it returns, so that each read of the file is visible.</summary>
    private sealed class CountingStream : Stream
    {
        private readonly MemoryStream _inner;

        public CountingStream(
            string content
        )
        {
            _inner = new MemoryStream(Encoding.UTF8.GetBytes(content), writable: false);
        }

        public long BytesRead { get; private set; }

        public override bool CanRead => true;

        public override bool CanSeek => true;

        public override bool CanWrite => false;

        public override long Length => _inner.Length;

        public override long Position
        {
            get => _inner.Position;
            set => _inner.Position = value;
        }

        public override int Read(
            byte[] buffer,
            int offset,
            int count
        ) => Count(_inner.Read(buffer, offset, count));

        public override int Read(
            Span<byte> buffer
        ) => Count(_inner.Read(buffer));

        public override async Task<int> ReadAsync(
            byte[] buffer,
            int offset,
            int count,
            CancellationToken cancellationToken
        ) => Count(
            await _inner
                .ReadAsync(buffer.AsMemory(offset, count), cancellationToken)
                .ConfigureAwait(false));

        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default
        ) => Count(
            await _inner
                .ReadAsync(buffer, cancellationToken)
                .ConfigureAwait(false));

        public override long Seek(
            long offset,
            SeekOrigin origin
        ) => _inner.Seek(offset, origin);

        public override void Flush() { }

        public override void SetLength(
            long value
        ) => throw new NotSupportedException();

        public override void Write(
            byte[] buffer,
            int offset,
            int count
        ) => throw new NotSupportedException();

        private int Count(
            int read
        )
        {
            BytesRead += read;

            return read;
        }
    }
}
