using System.Runtime.Versioning;

namespace Doka.Tabular.Tests;

/// <summary>
/// The encrypted content of a buffer file: what remains on the disk holds no plain bytes, reads return the written
/// bytes at any position, a changed file fails the read, and the stream is written once before it is read.
/// </summary>
public sealed class ProtectedFileStreamTests : IDisposable
{
    private static readonly byte[] s_marker = "customer-4711;secret@example.org"u8.ToArray();

    private readonly string _directory = Directory.CreateTempSubdirectory("tabular-tests-")
        .FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    /// <summary>Plain content over several chunks with the marker repeated, the last chunk incomplete.</summary>
    private static byte[] Content()
    {
        var content = new byte[2 * ProtectedFileStream.ChunkBytes + 1234];
        for (var offset = 0; offset + s_marker.Length <= content.Length; offset += s_marker.Length)
        {
            s_marker.CopyTo(content, offset);
        }

        return content;
    }

    /// <summary>A protected stream over a file that the test can still open and read itself.</summary>
    private (ProtectedFileStream Stream, string Path) Open()
    {
        var path = Path.Combine(_directory, $"{Guid.NewGuid():N}.tmp");
        var file = new FileStream(
            path,
            FileMode.CreateNew,
            FileAccess.ReadWrite,
            FileShare.ReadWrite,
            0,
            FileOptions.Asynchronous);

        return (new ProtectedFileStream(file), path);
    }

    private static async Task<byte[]> ReadFileAsync(
        string path
    )
    {
        await using var reader = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var bytes = new byte[reader.Length];
        await reader.ReadExactlyAsync(bytes, TestFiles.Token);

        return bytes;
    }

    private static bool Contains(
        byte[] haystack,
        byte[] needle
    ) => haystack
            .AsSpan()
            .IndexOf(needle)
        >= 0;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SealAsync_WrittenContent_LeavesNoPlainBytesOnTheDisk(
        bool asynchronous
    )
    {
        // Arrange
        var content = Content();
        var (stream, path) = Open();
        await using var owned = stream;

        // Act
        if (asynchronous)
        {
            await stream.WriteAsync(content, TestFiles.Token);
        }
        else
        {
            stream.Write(content);
        }

        await stream.SealAsync(TestFiles.Token);

        // Assert
        var stored = await ReadFileAsync(path);
        Assert.False(Contains(stored, s_marker));
        Assert.Equal(content.Length + 3 * 16, stored.Length);
    }

    [Fact]
    public async Task ReadAsync_SealedContentWrittenInUnevenPieces_ReturnsTheWrittenBytes()
    {
        // Arrange
        var content = Content();
        var (stream, _) = Open();
        await using var owned = stream;
        for (var offset = 0; offset < content.Length; offset += 7001)
        {
            await stream.WriteAsync(content.AsMemory(offset, Math.Min(7001, content.Length - offset)), TestFiles.Token);
        }

        await stream.SealAsync(TestFiles.Token);
        using var copy = new MemoryStream();

        // Act
        await stream.CopyToAsync(copy, TestFiles.Token);

        // Assert
        Assert.Equal(content, copy.ToArray());
        Assert.Equal(content.Length, stream.Length);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(65530, 20)]
    [InlineData(131072, 1234)]
    [InlineData(131000, 5000)]
    public async Task Read_SeekToAnyPosition_ReturnsTheBytesThere(
        int position,
        int count
    )
    {
        // Arrange
        var content = Content();
        var (stream, _) = Open();
        await using var owned = stream;
        await stream.WriteAsync(content, TestFiles.Token);
        await stream.SealAsync(TestFiles.Token);
        var read = new byte[count];

        // Act
        stream.Seek(position, SeekOrigin.Begin);
        var total = 0;
        while (total < count)
        {
            var got = stream.Read(read, total, count - total);
            if (got == 0)
            {
                break;
            }

            total += got;
        }

        // Assert
        var expected = content
            .Skip(position)
            .Take(count)
            .ToArray();

        Assert.Equal(expected, read[..total]);
    }

    [Fact]
    public async Task ReadAsync_ChangedStoredByte_FailsInsteadOfReturningChangedContent()
    {
        // Arrange
        var (stream, path) = Open();
        await using var owned = stream;
        await stream.WriteAsync(Content(), TestFiles.Token);
        await stream.SealAsync(TestFiles.Token);
        await using (var writer = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
        {
            writer.Position = ProtectedFileStream.ChunkBytes + 16 + 5;
            var value = writer.ReadByte();
            writer.Position--;
            writer.WriteByte((byte)(value ^ 0xFF));
        }

        stream.Position = ProtectedFileStream.ChunkBytes + 10;
        var buffer = new byte[10];

        // Act
        var exception = await Record.ExceptionAsync(async () => await stream.ReadExactlyAsync(buffer, TestFiles.Token));

        // Assert
        Assert.IsType<IOException>(exception);
    }

    [Fact]
    public async Task WriteAsync_AfterSeal_IsNotSupported()
    {
        // Arrange
        var (stream, _) = Open();
        await using var owned = stream;
        await stream.WriteAsync(s_marker, TestFiles.Token);
        await stream.SealAsync(TestFiles.Token);

        // Act
        var exception = await Record.ExceptionAsync(async () => await stream.WriteAsync(s_marker, TestFiles.Token));

        // Assert
        Assert.IsType<NotSupportedException>(exception);
        Assert.Equal((true, true, false), (stream.CanRead, stream.CanSeek, stream.CanWrite));
    }

    [Fact]
    public async Task ReadAsync_BeforeSeal_IsNotSupported()
    {
        // Arrange
        var (stream, _) = Open();
        await using var owned = stream;
        await stream.WriteAsync(s_marker, TestFiles.Token);

        // Act
        var exception =
            await Record.ExceptionAsync(async () => await stream.ReadExactlyAsync(new byte[4], TestFiles.Token));

        // Assert
        Assert.IsType<NotSupportedException>(exception);
        Assert.Equal((false, false, true), (stream.CanRead, stream.CanSeek, stream.CanWrite));
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public void CreateProtected_OnUnix_OnlyTheOwnerCanReadAndWriteTheFile()
    {
        // Arrange
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows has no Unix file mode.");
        var files = new TemporaryFiles(
            new ResourceLimits(
                0,
                0,
                true,
                _directory,
                null,
                null,
                null,
                null));

        // Act
        var file = files.CreateProtected();
        var mode = File.GetUnixFileMode(file.Path);
        file.TryDelete();

        // Assert
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, mode);
    }

    [Fact]
    public void CreateProtected_FileClosed_IsDeletedByTheOperatingSystemWithoutTheCleanup()
    {
        // Arrange
        var files = new TemporaryFiles(
            new ResourceLimits(
                0,
                0,
                true,
                _directory,
                null,
                null,
                null,
                null));

        var file = files.CreateProtected();

        // Act
        file.Stream.Dispose();

        // Assert
        Assert.False(File.Exists(file.Path));
    }
}
