namespace Doka.Tabular.Excel.Tests;

/// <summary>
/// The unpacked bytes of every read path count against one budget, so a ZIP bomb stops while it expands; the stream
/// is read-only and forward-only.
/// </summary>
public sealed class ExpansionCountingStreamTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static TheoryData<string> UnsupportedMembers
        => ["Length", "Position get", "Position set", "Seek", "SetLength", "Write"];

    [Fact]
    public void Read_WithinTheBudget_ReturnsTheInnerBytes()
    {
        // Arrange
        using var stream = new ExpansionCountingStream(new MemoryStream([1, 2, 3, 4]), new ExpansionBudget(4));
        var buffer = new byte[6];

        // Act
        var read = stream.Read(buffer, 1, 5);

        // Assert
        Assert.Equal(4, read);
        Assert.Equal([0, 1, 2, 3, 4, 0], buffer);
    }

    [Fact]
    public void Read_BeyondTheBudget_ThrowsTheExpandedBytesLimit()
    {
        // Arrange
        using var stream = new ExpansionCountingStream(new MemoryStream([1, 2, 3, 4, 5]), new ExpansionBudget(4));

        // Act
        var exception = Record.Exception(Calling(stream, input => input.Read(new byte[5], 0, 5)));

        // Assert
        var limit = Assert.IsType<TabularResourceException>(exception);
        Assert.Equal(TabularErrorCodes.Resource.LimitExceeded, limit.Error.Code);
        Assert.Contains("expanded bytes", limit.Error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReadAsync_ArrayWithinTheBudget_ReturnsTheInnerBytesAtTheOffset()
    {
        // Arrange
        await using var stream = new ExpansionCountingStream(new MemoryStream([7, 8]), new ExpansionBudget(2));
        var buffer = new byte[4];

        // WHY: The array overload is the checked read path; a method group keeps the call on it.
        Func<byte[], int, int, CancellationToken, Task<int>> readArray = stream.ReadAsync;

        // Act
        var read = await readArray(buffer, 2, 2, Token);

        // Assert
        Assert.Equal(2, read);
        Assert.Equal([0, 0, 7, 8], buffer);
    }

    [Fact]
    public async Task ReadAsync_ArrayBeyondTheBudget_ThrowsTheExpandedBytesLimit()
    {
        // Arrange
        await using var stream = new ExpansionCountingStream(new MemoryStream([7, 8, 9]), new ExpansionBudget(2));

        // WHY: The array overload is the checked read path; a method group keeps the call on it.
        Func<byte[], int, int, CancellationToken, Task<int>> readArray = stream.ReadAsync;

        // Act
        var exception = await Record.ExceptionAsync(() => readArray(new byte[3], 0, 3, Token));

        // Assert
        Assert.Equal(
            TabularErrorCodes.Resource.LimitExceeded,
            Assert.IsType<TabularResourceException>(exception)
                .Error.Code);
    }

    [Fact]
    public void Capabilities_CountingStream_IsReadOnlyAndForwardOnly()
    {
        // Act
        using var stream = new ExpansionCountingStream(new MemoryStream(), new ExpansionBudget(null));

        // Assert
        Assert.Equal((true, false, false), (stream.CanRead, stream.CanSeek, stream.CanWrite));
    }

    [Theory]
    [MemberData(nameof(UnsupportedMembers))]
    public void Members_SeekingOrWriting_AreNotSupported(
        string member
    )
    {
        // Arrange
        using var stream = new ExpansionCountingStream(new MemoryStream([1]), new ExpansionBudget(null));

        // Act
        var exception = Record.Exception(Calling(stream, member));

        // Assert
        Assert.IsType<NotSupportedException>(exception);
    }

    [Fact]
    public void Flush_ReadOnlyStream_DoesNotThrow()
    {
        // Arrange
        using var stream = new ExpansionCountingStream(new MemoryStream([1]), new ExpansionBudget(null));

        // Act
        var exception = Record.Exception(stream.Flush);

        // Assert
        Assert.Null(exception);
    }

    [Fact]
    public void Dispose_CountingStream_DisposesTheInnerStream()
    {
        // Arrange
        var inner = new MemoryStream([1]);
        var stream = new ExpansionCountingStream(inner, new ExpansionBudget(null));

        // Act
        stream.Dispose();

        // Assert
        Assert.False(inner.CanRead);
    }

    /// <summary>Defers a call on the stream, so the test records what the call throws.</summary>
    private static Func<object?> Calling(
        Stream stream,
        Func<Stream, object?> call
    ) => () => call(stream);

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
            case "Seek":
                stream.Seek(0, SeekOrigin.Begin);
                break;
            case "SetLength":
                stream.SetLength(0);
                break;
            default:
                stream.Write([1], 0, 1);
                break;
        }
    };
}
