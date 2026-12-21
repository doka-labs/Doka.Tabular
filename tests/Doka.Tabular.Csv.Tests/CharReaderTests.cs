namespace Doka.Tabular.Csv.Tests;

/// <summary>
/// The record source reads a character only after it has peeked it, so these cases of the reader are reachable only
/// through the reader itself.
/// </summary>
public sealed class CharReaderTests
{
    [Fact]
    public async Task ReadAsync_EmptyBuffer_DecodesNextCharacter()
    {
        // Arrange
        var reader = new CharReader(new MemoryStream("ab"u8.ToArray()), Encoding.UTF8, ReadOnlyMemory<byte>.Empty);

        // Act
        var character = await reader.ReadAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal('a', character);
    }

    [Fact]
    public async Task ReadAsync_EndOfInput_ReturnsMinusOne()
    {
        // Arrange
        var reader = new CharReader(new MemoryStream(), Encoding.UTF8, ReadOnlyMemory<byte>.Empty);

        // Act
        var character = await reader.ReadAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(-1, character);
    }
}
