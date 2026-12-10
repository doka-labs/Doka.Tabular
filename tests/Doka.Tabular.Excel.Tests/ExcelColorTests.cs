namespace Doka.Tabular.Excel.Tests;

/// <summary>The <c>#RRGGBB</c> form of a color and its case-insensitive identity.</summary>
public sealed class ExcelColorTests
{
    [Fact]
    public void Create_LowerCaseColor_IsKeptInUpperCase()
    {
        // Act
        var color = ExcelColor.Create("#3a5a8c");

        // Assert
        Assert.Equal(("#3A5A8C", "#3A5A8C"), (color.Hex, color.ToString()));
    }

    [Theory]
    [InlineData("3A5A8C")]
    [InlineData("#3A5A8")]
    [InlineData("#3A5A8C0")]
    [InlineData("#3G5A8C")]
    [InlineData("")]
    public void Create_TextOtherThanSixHexDigitsAfterAHash_IsRejected(
        string value
    )
    {
        // Act
        var exception = Record.Exception(() => ExcelColor.Create(value));

        // Assert
        Assert.Equal(
            "value",
            Assert.IsType<ArgumentException>(exception)
                .ParamName);
    }

    [Fact]
    public void Equals_SameColorInAnotherCase_IsEqualWithTheSameHashCode()
    {
        // Arrange
        var color = ExcelColor.Create("#3a5a8c");
        object other = ExcelColor.Create("#3A5A8C");

        // Act
        var equal = color.Equals(other);

        // Assert
        Assert.True(equal);
        Assert.Equal(color.GetHashCode(), other.GetHashCode());
    }

    [Fact]
    public void Equals_OtherColorNullOrOtherType_IsNotEqual()
    {
        // Arrange
        var color = ExcelColor.Create("#3A5A8C");
        object sameText = "#3A5A8C";

        // Act
        var other = color.Equals(ExcelColor.Create("#3A5A8D"));
        var text = color.Equals(sameText);
        var none = color.Equals(null);

        // Assert
        Assert.Equal((false, false, false), (other, text, none));
    }
}
