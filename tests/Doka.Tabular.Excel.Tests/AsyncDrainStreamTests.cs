namespace Doka.Tabular.Excel.Tests;

/// <summary>
/// Every write of the archive is buffered and reaches the output only through an asynchronous drain; the stream is
/// write-only and forward-only.
/// </summary>
public sealed class AsyncDrainStreamTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static TheoryData<string> UnsupportedMembers
        => ["Length", "Position get", "Position set", "Read", "Seek", "SetLength"];

    [Fact]
    public async Task DrainAsync_BytesOfEveryWritePath_ReachTheOutputInOrder()
    {
        // Arrange
        var output = new MemoryStream();
        await using var stream = new AsyncDrainStream(output);

        // WHY: The array overload is one of the checked write paths; a method group keeps the call on it.
        Func<byte[], int, int, CancellationToken, Task> writeArray = stream.WriteAsync;
        stream.Write([0, 1, 2], 1, 2);
        stream.Write([3]);
        await writeArray([9, 4, 5], 1, 2, Token);
        await stream.WriteAsync(new ReadOnlyMemory<byte>([6]), Token);

        // Act
        await stream.DrainAsync(0, Token);

        // Assert
        Assert.Equal([1, 2, 3, 4, 5, 6], output.ToArray());
    }

    [Fact]
    public async Task WriteAsync_ArrayBeforeTheDrain_DoesNotReachTheOutput()
    {
        // Arrange
        var output = new MemoryStream();
        await using var stream = new AsyncDrainStream(output);

        // WHY: The array overload is the checked write path; a method group keeps the call on it.
        Func<byte[], int, int, CancellationToken, Task> writeArray = stream.WriteAsync;

        // Act
        await writeArray([1, 2, 3], 0, 3, Token);

        // Assert
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public async Task DrainAsync_FewerBytesThanTheThreshold_KeepsThemBuffered()
    {
        // Arrange
        var output = new MemoryStream();
        await using var stream = new AsyncDrainStream(output);
        stream.Write([1, 2, 3], 0, 3);

        // Act
        await stream.DrainAsync(4, Token);

        // Assert
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public async Task DrainAsync_SecondDrain_WritesOnlyTheBytesWrittenSinceTheFirst()
    {
        // Arrange
        var output = new MemoryStream();
        await using var stream = new AsyncDrainStream(output);
        stream.Write([1, 2], 0, 2);
        await stream.DrainAsync(2, Token);
        stream.Write([3], 0, 1);

        // Act
        await stream.DrainAsync(1, Token);

        // Assert
        Assert.Equal([1, 2, 3], output.ToArray());
    }

    [Fact]
    public async Task Flush_BufferedBytes_StayBuffered()
    {
        // Arrange
        // WHY: The archive flushes synchronously; a flush must not pass bytes to an output that rejects sync writes.
        var output = new MemoryStream();
        await using var stream = new AsyncDrainStream(output);
        stream.Write([1, 2], 0, 2);

        // Act
        stream.Flush();
        await stream.FlushAsync(Token);

        // Assert
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public void Dispose_DrainStream_LeavesTheOutputOpen()
    {
        // Arrange
        // WHY: The caller owns the output; only the buffer belongs to the drain stream.
        var output = new MemoryStream();
        var stream = new AsyncDrainStream(output);

        // Act
        stream.Dispose();

        // Assert
        Assert.True(output.CanWrite);
    }

    [Fact]
    public void Capabilities_DrainStream_IsWriteOnlyAndForwardOnly()
    {
        // Act
        using var stream = new AsyncDrainStream(new MemoryStream());

        // Assert
        Assert.Equal((false, false, true), (stream.CanRead, stream.CanSeek, stream.CanWrite));
    }

    [Theory]
    [MemberData(nameof(UnsupportedMembers))]
    public void Members_ReadingOrSeeking_AreNotSupported(
        string member
    )
    {
        // Arrange
        using var stream = new AsyncDrainStream(new MemoryStream());

        // Act
        var exception = Record.Exception(Calling(stream, member));

        // Assert
        Assert.IsType<NotSupportedException>(exception);
    }

    /// <summary>Defers a call of the named member, so the test records what the call throws.</summary>
    private static Action Calling(
        Stream stream,
        string member
    ) => () =>
    {
        switch (member)
        {
            case "Length":
                _ = stream.Length;
                break;
            case "Position get":
                _ = stream.Position;
                break;
            case "Position set":
                stream.Position = 0;
                break;
            case "Read":
                _ = stream.Read(new byte[1], 0, 1);
                break;
            case "Seek":
                stream.Seek(0, SeekOrigin.Begin);
                break;
            default:
                stream.SetLength(0);
                break;
        }
    };
}
