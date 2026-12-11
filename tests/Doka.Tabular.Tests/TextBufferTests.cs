namespace Doka.Tabular.Tests;

/// <summary>Growth of the reused character buffer for formatted values longer than its free space.</summary>
public sealed class TextBufferTests
{
    [Fact]
    public void AppendFormatted_ValueLongerThanTheFreeSpace_GrowsAndKeepsEarlierViews()
    {
        // Arrange
        var buffer = new TextBuffer(8);
        buffer.Append("ab");
        var earlier = buffer.Slice(0);
        var stamp = new DateTime(2024, 4, 1, 8, 30, 0);
        var format = $"yyyy-MM-dd'{new string('x', 100)}'";

        // Act
        buffer.AppendFormatted(stamp, format, CultureInfo.InvariantCulture);

        // Assert
        Assert.Equal(
            "ab2024-04-01" + new string('x', 100),
            buffer
                .Slice(0)
                .ToString());

        Assert.Equal("ab", earlier.ToString());
    }
}
