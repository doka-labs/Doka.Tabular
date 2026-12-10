using System.Security.Cryptography;

namespace Doka.Tabular.Tests;

/// <summary>
/// The stream views of an import and an export file: the byte limit of a seekable input, the counting and hashing
/// view, the view that leaves a caller-owned stream open, and the read-only view of buffered content.
/// </summary>
public sealed class InputStreamTests
{
    private static readonly byte[] s_data = [1, 2, 3, 4, 5, 6];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void Read_BoundedInputUpToTheLimitFromItsStart_ReturnsTheBytes()
    {
        // Arrange
        var inner = new MemoryStream(s_data) { Position = 2 };
        using var bounded = new BoundedSeekableStream(inner, 3);
        var buffer = new byte[3];

        // Act
        var read = bounded.Read(buffer, 0, 3);

        // Assert
        Assert.Equal(3, read);
        Assert.Equal([3, 4, 5], buffer);
        Assert.Equal((5L, 6L), (bounded.Position, bounded.Length));
    }

    [Fact]
    public void Read_BoundedInputOneByteBeyondTheLimit_IsALimitError()
    {
        // Arrange
        var inner = new MemoryStream(s_data) { Position = 2 };
        using var bounded = new BoundedSeekableStream(inner, 3);

        // Act
        var exception = Record.Exception(Calling(bounded, input => input.Read(new byte[4].AsSpan())));

        // Assert
        Assert.Equal(
            TabularErrorCodes.Resource.LimitExceeded,
            Assert.IsType<TabularResourceException>(exception)
                .Error.Code);
    }

    [Fact]
    public async Task ReadAsync_BoundedInputArrayBeyondTheLimit_IsALimitError()
    {
        // Arrange
        await using var bounded = new BoundedSeekableStream(new MemoryStream(s_data), 5);

        // Act
        var exception = await Record.ExceptionAsync(() => ReadArrayAsync(bounded, new byte[6], 0, 6));

        // Assert
        Assert.IsType<TabularResourceException>(exception);
    }

    [Fact]
    public async Task ReadAsync_BoundedInputArrayAtTheLimit_ReturnsTheBytes()
    {
        // Arrange
        await using var bounded = new BoundedSeekableStream(new MemoryStream(s_data), 6);
        var buffer = new byte[8];

        // Act
        var read = await ReadArrayAsync(bounded, buffer, 1, 6);

        // Assert
        Assert.Equal(6, read);
        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 0], buffer);
    }

    [Fact]
    public void Seek_BoundedInput_MovesTheInnerStream()
    {
        // Arrange
        var inner = new MemoryStream(s_data);
        using var bounded = new BoundedSeekableStream(inner, 6);

        // Act
        var position = bounded.Seek(-2, SeekOrigin.End);

        // Assert
        Assert.Equal((4L, 4L), (position, inner.Position));
        Assert.Equal((true, true, false), (bounded.CanRead, bounded.CanSeek, bounded.CanWrite));
    }

    [Theory]
    [InlineData(nameof(Stream.Write))]
    [InlineData(nameof(Stream.SetLength))]
    public void Write_BoundedInput_IsNotSupportedAndLeavesTheInput(
        string member
    )
    {
        // Arrange
        var inner = new MemoryStream();
        inner.Write(s_data);
        inner.Position = 0;
        using var bounded = new BoundedSeekableStream(inner, 6);

        // Act
        var exception = Record.Exception(Calling(bounded, input => Change(input, member)));

        // Assert
        Assert.IsType<NotSupportedException>(exception);
        Assert.Equal(s_data, inner.ToArray());
    }

    [Fact]
    public void Position_BoundedInputSetBack_ReadsTheBytesAgain()
    {
        // Arrange
        var inner = new MemoryStream(s_data);
        using var bounded = new BoundedSeekableStream(inner, 6);
        bounded.ReadExactly(new byte[4]);

        // Act
        bounded.Position = 1;
        var read = bounded.ReadByte();

        // Assert
        Assert.Equal(2, read);
    }

    [Fact]
    public void Read_CountingInputArray_CountsTheBytesAndHashesThem()
    {
        // Arrange
        using var counting = new CountingReadStream(new MemoryStream(s_data), null, hash: true);
        var buffer = new byte[8];

        // Act
        var read = counting.Read(buffer, 0, 8);

        // Assert
        Assert.Equal(6, read);
        Assert.Equal((6L, 6L), (counting.BytesRead, counting.Position));
        Assert.Equal(Sha256Hash.FromBytes(SHA256.HashData(s_data)), counting.Hash());
    }

    [Fact]
    public void Read_CountingInputBeyondTheLimit_IsALimitError()
    {
        // Arrange
        using var counting = new CountingReadStream(new MemoryStream(s_data), 5, hash: false);

        // Act
        var exception = Record.Exception(Calling(counting, input => input.Read(new byte[8], 0, 8)));

        // Assert
        Assert.Equal(
            TabularErrorCodes.Resource.LimitExceeded,
            Assert.IsType<TabularResourceException>(exception)
                .Error.Code);
    }

    [Fact]
    public async Task ReadAsync_CountingInputArray_CountsOnlyTheReadBytes()
    {
        // Arrange
        await using var counting = new CountingReadStream(new MemoryStream(s_data), 6, hash: false);
        var buffer = new byte[10];

        // Act
        var read = await ReadArrayAsync(counting, buffer, 2, 4);

        // Assert
        Assert.Equal((4, 4L), (read, counting.BytesRead));
        Assert.Equal([0, 0, 1, 2, 3, 4, 0, 0, 0, 0], buffer);
        Assert.Null(counting.Hash());
    }

    [Theory]
    [InlineData(nameof(Stream.Seek))]
    [InlineData(nameof(Stream.Length))]
    [InlineData(nameof(Stream.Position))]
    [InlineData(nameof(Stream.SetLength))]
    [InlineData(nameof(Stream.Write))]
    public void Seek_CountingInputOrAnyWriteOrLengthMember_IsNotSupported(
        string member
    )
    {
        // Arrange
        using var counting = new CountingReadStream(new MemoryStream(s_data), null, hash: false);

        // Act
        var exception = Record.Exception(Calling(counting, input => Change(input, member)));

        // Assert
        Assert.IsType<NotSupportedException>(exception);
        Assert.Equal(
            (true, false, false, 0L),
            (counting.CanRead, counting.CanSeek, counting.CanWrite, counting.BytesRead));
    }

    [Fact]
    public void Dispose_CountingInputWithHash_ReleasesTheHash()
    {
        // Arrange
        var counting = new CountingReadStream(new MemoryStream(s_data), null, hash: true);

        // Act
        counting.Dispose();

        // Assert
        Assert.Throws<ObjectDisposedException>(counting.Hash);
    }

    [Fact]
    public void Dispose_CountingInputWithoutHash_LeavesNoHash()
    {
        // Arrange
        var counting = new CountingReadStream(new MemoryStream(s_data), null, hash: false);

        // Act
        counting.Dispose();

        // Assert
        Assert.Null(counting.Hash());
    }

    [Fact]
    public async Task WriteAsync_NonClosingViewOfAWritableStream_ReachesTheStreamThatStaysOpenAfterDispose()
    {
        // Arrange
        var inner = new MemoryStream();
        var view = new NonClosingStream(inner);

        // Act
        // WHY: The bytes of every write overload and the open stream after disposing the view form one contract.
        view.Write([1, 2], 0, 2);
        await WriteArrayAsync(view, [3, 4], 0, 2);
        await view.WriteAsync(new ReadOnlyMemory<byte>([5]), Token);
        view.Flush();
        await view.FlushAsync(Token);
        await view.DisposeAsync();

        // Assert
        Assert.Equal([1, 2, 3, 4, 5], inner.ToArray());
        Assert.True(inner.CanWrite);
        Assert.Equal(5, inner.Length);
    }

    [Fact]
    public async Task ReadAsync_NonClosingViewArray_ReadsFromTheCurrentPosition()
    {
        // Arrange
        var inner = new MemoryStream(s_data);
        await using var view = new NonClosingStream(inner);
        view.Position = 4;
        var buffer = new byte[4];

        // Act
        var read = await ReadArrayAsync(view, buffer, 0, 4);

        // Assert
        Assert.Equal(2, read);
        Assert.Equal([5, 6, 0, 0], buffer);
    }

    [Fact]
    public void SetLength_NonClosingView_ChangesTheStreamAndSeekMovesIt()
    {
        // Arrange
        var inner = new MemoryStream();
        inner.Write(s_data);
        using var view = new NonClosingStream(inner);

        // Act
        view.SetLength(3);
        var position = view.Seek(1, SeekOrigin.Begin);

        // Assert
        Assert.Equal((3L, 1L), (view.Length, position));
        Assert.Equal([1, 2, 3], inner.ToArray());
        Assert.True(view.CanWrite);
    }

    [Fact]
    public void CanWrite_NonClosingViewOfAReadOnlyStream_IsFalseAndWritesAreRejected()
    {
        // Arrange
        using var view = new NonClosingStream(new MemoryStream(s_data, writable: false));

        // Act
        var exception = Record.Exception(Calling(view, input => input.Write([1], 0, 1)));

        // Assert
        Assert.IsType<NotSupportedException>(exception);
        Assert.False(view.CanWrite);
    }

    [Fact]
    public async Task ReadAsync_OwnedViewArray_ReadsTheBufferedContent()
    {
        // Arrange
        await using var owned = new OwnedReadStream(new MemoryStream(s_data), null, null);
        owned.Position = 1;
        var buffer = new byte[3];

        // Act
        var read = await ReadArrayAsync(owned, buffer, 0, 3);

        // Assert
        Assert.Equal(3, read);
        Assert.Equal([2, 3, 4], buffer);
    }

    [Fact]
    public void Read_OwnedViewArrayAfterSeek_ReadsFromThePosition()
    {
        // Arrange
        using var owned = new OwnedReadStream(new MemoryStream(s_data), null, null);
        owned.Seek(-1, SeekOrigin.End);
        var buffer = new byte[2];

        // Act
        var read = owned.Read(buffer, 0, 2);

        // Assert
        Assert.Equal(1, read);
        Assert.Equal([6, 0], buffer);
    }

    [Theory]
    [InlineData(nameof(Stream.Write))]
    [InlineData(nameof(Stream.SetLength))]
    public void Write_OwnedView_IsNotSupportedAndLeavesTheContent(
        string member
    )
    {
        // Arrange
        var inner = new MemoryStream();
        inner.Write(s_data);
        using var owned = new OwnedReadStream(inner, null, null);

        // Act
        var exception = Record.Exception(Calling(owned, input => Change(input, member)));

        // Assert
        Assert.IsType<NotSupportedException>(exception);
        Assert.False(owned.CanWrite);
        Assert.Equal(s_data, inner.ToArray());
    }

    [Theory]
    [InlineData(nameof(BoundedSeekableStream))]
    [InlineData(nameof(CountingReadStream))]
    [InlineData(nameof(OwnedReadStream))]
    public void Flush_ReadOnlyView_KeepsTheContentAndThePosition(
        string view
    )
    {
        // Arrange
        var inner = new MemoryStream(s_data);
        using Stream stream = view switch
        {
            nameof(BoundedSeekableStream) => new BoundedSeekableStream(inner, 6),
            nameof(CountingReadStream) => new CountingReadStream(inner, null, hash: false),
            _ => new OwnedReadStream(inner, null, null),
        };

        stream.ReadExactly(new byte[2]);

        // Act
        stream.Flush();

        // Assert
        Assert.Equal(2, inner.Position);
        Assert.Equal(s_data, inner.ToArray());
    }

    /// <summary>
    /// Calls the array overload of <see cref="Stream.ReadAsync(byte[], int, int, CancellationToken)" />.
    /// </summary>
    private static Task<int> ReadArrayAsync(
        Stream stream,
        byte[] buffer,
        int offset,
        int count
    )
    {
        // WHY: The array overload is the member under test. CA1835 recommends the memory overload to callers and
        // rejects a direct call; the method group reaches the overload as classic callers of the array API do.
        Func<byte[], int, int, CancellationToken, Task<int>> read = stream.ReadAsync;

        return read(buffer, offset, count, Token);
    }

    /// <summary>
    /// Calls the array overload of <see cref="Stream.WriteAsync(byte[], int, int, CancellationToken)" />.
    /// </summary>
    private static Task WriteArrayAsync(
        Stream stream,
        byte[] buffer,
        int offset,
        int count
    )
    {
        // WHY: The array overload is the member under test; see ReadArrayAsync.
        Func<byte[], int, int, CancellationToken, Task> write = stream.WriteAsync;

        return write(buffer, offset, count, Token);
    }

    /// <summary>Defers a call on the stream, so a test records what the call throws.</summary>
    private static Action Calling(
        Stream stream,
        Action<Stream> call
    ) => () => call(stream);

    /// <summary>Defers a call on the stream that returns a value, so a test records what the call throws.</summary>
    private static Func<object?> Calling(
        Stream stream,
        Func<Stream, object?> call
    ) => () => call(stream);

    /// <summary>Calls the named member that would change or reposition the stream.</summary>
    private static void Change(
        Stream stream,
        string member
    )
    {
        switch (member)
        {
            case nameof(Stream.Write):
                stream.Write([9], 0, 1);
                break;
            case nameof(Stream.SetLength):
                stream.SetLength(1);
                break;
            case nameof(Stream.Seek):
                stream.Seek(0, SeekOrigin.Begin);
                break;
            case nameof(Stream.Length):
                _ = stream.Length;
                break;
            case nameof(Stream.Position):
                stream.Position = 0;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(member), member, "The member is not a change.");
        }
    }
}
