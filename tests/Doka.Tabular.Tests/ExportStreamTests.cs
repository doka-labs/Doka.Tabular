namespace Doka.Tabular.Tests;

/// <summary>
/// The write-only streams an export hands to its writer: synchronous writes reach the target like asynchronous ones,
/// failures are tracked, the budget applies, and every reading or seeking member is rejected.
/// </summary>
public sealed class ExportStreamTests : IDisposable
{
    private static readonly byte[] s_bytes = [1, 2, 3, 4, 5];

    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"tabular-{Guid.NewGuid():N}");

    public ExportStreamTests()
    {
        Directory.CreateDirectory(_directory);
    }

    public static TheoryData<string> Kinds => ["tracking", "accounting", "spill"];

    public static TheoryData<string, string> RejectedMembers => new()
    {
        { "tracking", "Read" },
        { "tracking", "Seek" },
        { "tracking", "SetLength" },
        { "tracking", "SetPosition" },
        { "tracking", "Length" },
        { "accounting", "Read" },
        { "accounting", "Seek" },
        { "accounting", "SetLength" },
        { "accounting", "SetPosition" },
        { "spill", "Read" },
        { "spill", "Seek" },
        { "spill", "SetLength" },
        { "spill", "SetPosition" },
    };

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task Write_EveryOverload_AppendsTheBytesInOrder(
        string kind
    )
    {
        // Arrange
        await using var target = Open(kind, long.MaxValue);

        // Act
        WriteSynchronously(target.Stream);
        await target.Stream.WriteAsync(s_bytes.AsMemory(3, 2), TestFiles.Token);
        await target.Stream.FlushAsync(TestFiles.Token);

        // Assert
        Assert.Equal(s_bytes, await target.WrittenAsync());
        Assert.Equal(5L, target.Stream.Position);
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task CanRead_WriteOnlyStream_IsWritableButNeitherReadableNorSeekable(
        string kind
    )
    {
        // Arrange
        await using var target = Open(kind, long.MaxValue);

        // Act
        var capabilities = (target.Stream.CanRead, target.Stream.CanSeek, target.Stream.CanWrite);

        // Assert
        Assert.Equal((false, false, true), capabilities);
    }

    [Theory]
    [MemberData(nameof(RejectedMembers))]
    public async Task Members_ReadingOrSeeking_ThrowNotSupportedException(
        string kind,
        string member
    )
    {
        // Arrange
        await using var target = Open(kind, long.MaxValue);
        var stream = target.Stream;

        // Act
        var exception = Record.Exception(() =>
        {
            switch (member)
            {
                case "Read":
                    _ = stream.Read(new byte[1], 0, 1);

                    break;
                case "Seek":
                    _ = stream.Seek(0, SeekOrigin.Begin);

                    break;
                case "SetLength":
                    stream.SetLength(0);

                    break;
                case "SetPosition":
                    stream.Position = 0;

                    break;
                default:
                    _ = stream.Length;

                    break;
            }
        });

        // Assert
        Assert.IsType<NotSupportedException>(exception);
    }

    [Theory]
    [InlineData("accounting")]
    [InlineData("spill")]
    public async Task Length_BufferedStream_IsTheNumberOfWrittenBytes(
        string kind
    )
    {
        // Arrange
        await using var target = Open(kind, long.MaxValue);
        await target.Stream.WriteAsync(s_bytes.AsMemory(0, 3), TestFiles.Token);

        // Act
        var length = target.Stream.Length;

        // Assert
        Assert.Equal(3L, length);
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(4, false)]
    public async Task Write_SynchronousWriteIntoATemporaryFile_IsAccountedAgainstTheBudget(
        long maxTemporaryBytes,
        bool succeeds
    )
    {
        // Arrange
        await using var target = Open("accounting", maxTemporaryBytes);
        var stream = target.Stream;

        // Act
        var exception = Record.Exception(() => stream.Write(s_bytes, 0, 5));

        // Assert
        Assert.Equal(
            succeeds
                ? null
                : TabularErrorCodes.Resource.LimitExceeded,
            (exception as TabularResourceException)?.Error.Code);

        Assert.Equal(
            succeeds
                ? 5L
                : 0L,
            stream.Length);
    }

    [Fact]
    public void Write_SynchronousWriteOfTheCallerStreamFails_MarksTheWriteAsFailed()
    {
        // Arrange
        var tracking = new TrackingWriteStream(new FailingStream());

        // Act
        var exception = Record.Exception(() => tracking.Write(s_bytes, 0, 5));

        // Assert
        Assert.IsType<IOException>(exception);
        Assert.Equal((true, 0L), (tracking.WriteFailed, tracking.BytesWritten));
    }

    [Fact]
    public void Write_SynchronousWriteOfTheCallerStreamSucceeds_CountsTheBytes()
    {
        // Arrange
        var tracking = new TrackingWriteStream(new MemoryStream());

        // Act
        tracking.Write(s_bytes, 0, 5);

        // Assert
        Assert.Equal((false, 5L), (tracking.WriteFailed, tracking.BytesWritten));
    }

    [Fact]
    public void Flush_SynchronousFlushOfTheCallerStreamFails_MarksTheWriteAsFailed()
    {
        // Arrange
        var tracking = new TrackingWriteStream(new FailingStream());

        // Act
        var exception = Record.Exception(tracking.Flush);

        // Assert
        Assert.IsType<IOException>(exception);
        Assert.True(tracking.WriteFailed);
    }

    [Fact]
    public void Flush_SynchronousFlushOfTheCallerStreamSucceeds_KeepsTheWriteIntact()
    {
        // Arrange
        var tracking = new TrackingWriteStream(new MemoryStream());

        // Act
        tracking.Flush();

        // Assert
        Assert.False(tracking.WriteFailed);
    }

    /// <summary>The synchronous overloads, which a writer of an export may call instead of the asynchronous ones.</summary>
    private static void WriteSynchronously(
        Stream stream
    )
    {
        stream.Write(s_bytes, 0, 2);
        stream.Write(s_bytes.AsSpan(2, 1));
        stream.Flush();
    }

    private Target Open(
        string kind,
        long maxTemporaryBytes
    )
    {
        var files = new TemporaryFiles(
            new ResourceLimits(
                0,
                0,
                true,
                _directory,
                maxTemporaryBytes,
                null,
                null,
                null));

        return kind switch
        {
            "tracking" => new Target(new MemoryStream(), files),
            "accounting" => new Target(files.Create(), files),
            _ => new Target(new SpillBuffer(0, true, files, "the test buffer"), files),
        };
    }

    /// <summary>One write-only stream over its target and a way to read back what reached the target.</summary>
    private sealed class Target : IAsyncDisposable
    {
        private readonly SpillBuffer? _buffer;
        private readonly TemporaryFile? _file;
        private readonly TemporaryFiles _files;
        private readonly MemoryStream? _memory;

        public Target(
            MemoryStream memory,
            TemporaryFiles files
        )
        {
            _files = files;
            _memory = memory;
            Stream = new TrackingWriteStream(memory);
        }

        public Target(
            TemporaryFile file,
            TemporaryFiles files
        )
        {
            _files = files;
            _file = file;
            Stream = new AccountingStream(file);
        }

        public Target(
            SpillBuffer buffer,
            TemporaryFiles files
        )
        {
            _files = files;
            _buffer = buffer;
            Stream = new SpillWriteStream(buffer);
        }

        public Stream Stream { get; }

        public async ValueTask DisposeAsync()
        {
            if (_buffer is not null)
            {
                await _buffer.DisposeAsync();
            }

            if (_file is not null)
            {
                await _file.Stream.DisposeAsync();
            }

            _ = _files.CleanupAll();
        }

        public async Task<byte[]> WrittenAsync()
        {
            if (_memory is not null)
            {
                return _memory.ToArray();
            }

            if (_file is not null)
            {
                // WHY: The temporary file is opened exclusively, so its own stream reads it back.
                var end = _file.Stream.Position;
                _file.Stream.Position = 0;
                var written = new byte[end];
                await _file.Stream.ReadExactlyAsync(written, TestFiles.Token);

                return written;
            }

            await using var view = await _buffer!.CompleteAsync(TestFiles.Token);

            return TestInput.AllBytes(view);
        }
    }

    /// <summary>A caller stream whose writes and flushes fail.</summary>
    private sealed class FailingStream : MemoryStream
    {
        public override void Write(
            byte[] buffer,
            int offset,
            int count
        ) => throw new IOException("disk full");

        public override void Write(
            ReadOnlySpan<byte> buffer
        ) => throw new IOException("disk full");

        public override void Flush() => throw new IOException("disk full");
    }
}
