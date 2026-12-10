namespace Doka.Tabular.Tests;

/// <summary>
/// The exact reading of written number texts takes the same stand-ins as the culture parser of .NET: a hyphen for a
/// minus character, a space for a no-break space in a separator, and control white space before the number.
/// </summary>
public sealed partial class ConversionTests
{
    public static TheoryData<int> MinusCharacters => [0x2012, 0x207B, 0x208B, 0x2212, 0x2796, 0xFE63, 0xFF0D];

    public static TheoryData<int> NoBreakSpaces => [0x00A0, 0x202F];

    public static TheoryData<char> ParserWhiteSpace => ['\t', '\n', '\v', '\f', '\r', ' '];

    [Theory]
    [MemberData(nameof(MinusCharacters))]
    public void DigitsOf_HyphenUnderAMinusCharacterAsNegativeSign_ReadsTheNegativeNumberLikeTheParser(
        int minus
    )
    {
        // Arrange
        var format = InvariantNumbers();
        format.NegativeSign = ((char)minus).ToString();

        // Act
        var read = NumberRules.DigitsOf("-12.5", format, negative: true);

        // Assert
        Assert.Equal(-12.5m, decimal.Parse("-12.5", NumberStyles.Any, format));
        Assert.Equal(new ExactDecimal(true, 125, -1), read);
    }

    [Fact]
    public void DigitsOf_HyphenUnderAnotherNegativeSign_IsNoNumberLikeForTheParser()
    {
        // Arrange
        var format = InvariantNumbers();
        format.NegativeSign = "~";

        // Act
        var read = NumberRules.DigitsOf("-12.5", format, negative: true);

        // Assert
        Assert.False(decimal.TryParse("-12.5", NumberStyles.Any, format, out _));
        Assert.Null(read);
    }

    [Theory]
    [MemberData(nameof(NoBreakSpaces))]
    public void DigitsOf_SpaceForANoBreakSpaceGroupSeparator_ReadsTheGroupedNumberLikeTheParser(
        int space
    )
    {
        // Arrange
        var format = InvariantNumbers();
        format.NumberGroupSeparator = ((char)space).ToString();
        format.NumberDecimalSeparator = ",";

        // Act
        var read = NumberRules.DigitsOf("1 234,5", format, negative: false);

        // Assert
        Assert.Equal(1234.5m, decimal.Parse("1 234,5", NumberStyles.Any, format));
        Assert.Equal(new ExactDecimal(false, 12345, -1), read);
    }

    [Theory]
    [MemberData(nameof(ParserWhiteSpace))]
    public void DigitsOf_LeadingWhiteSpaceOfTheParser_IsSkipped(
        char white
    )
    {
        // Arrange
        var text = white + "12";

        // Act
        var read = NumberRules.DigitsOf(text, InvariantNumbers(), negative: false);

        // Assert
        Assert.Equal(12m, decimal.Parse(text, NumberStyles.Any, CultureInfo.InvariantCulture));
        Assert.Equal(new ExactDecimal(false, 12, 0), read);
    }

    [Fact]
    public void DigitsOf_LeadingNoBreakSpace_IsNoNumberLikeForTheParser()
    {
        // Arrange
        var text = (char)0x00A0 + "12";

        // Act
        var read = NumberRules.DigitsOf(text, InvariantNumbers(), negative: false);

        // Assert
        Assert.False(decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out _));
        Assert.Null(read);
    }

    private static NumberFormatInfo InvariantNumbers() => (NumberFormatInfo)NumberFormatInfo.InvariantInfo.Clone();
}
