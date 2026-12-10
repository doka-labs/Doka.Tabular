namespace Doka.Tabular.Tests;

/// <summary>Signs of exponents, positive signs, and currency symbols after the number.</summary>
public sealed partial class ConversionTests
{
    [Theory]
    [InlineData("1e-2", "0.01")]
    [InlineData("1e+2", "100")]
    [InlineData("1e\u22122", "0.01")]
    public async Task ImportAsync_ExponentSignUnderACultureWithAnotherMinusSign_AcceptsTheAsciiAndTheCultureSign(
        string text,
        string expected
    )
    {
        // Act
        var report = await ReadAsync(
            TabularType.Csv,
            text,
            Map<decimal>(c => c
                .AllowExponent()
                .Culture(MinusSignCulture())));

        // Assert
        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), ValueOf(report));
    }

    [Theory]
    [InlineData("1e")]
    [InlineData("1e-")]
    [InlineData("1e1234567890")]
    public async Task ImportAsync_ExponentWithoutDigitsOrWithMoreThanNineDigits_IsAnInvalidFormat(
        string text
    )
    {
        // Act
        var report = await ReadAsync(TabularType.Csv, text, Map<decimal>(c => c.AllowExponent()));

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.InvalidFormat, ErrorOf(report));
    }

    [Fact]
    public async Task ImportAsync_LeadingPositiveSignOfTheCulture_IsAPositiveNumber()
    {
        // Act
        var report = await ReadAsync(TabularType.Csv, "plus5", Map<int>(c => c.Culture(PlusWordCulture())));

        // Assert
        Assert.Equal(5, ValueOf(report));
    }

    [Theory]
    [InlineData("12.50 EUR")]
    [InlineData("EUR 12.50")]
    public async Task ImportAsync_CurrencySymbolBeforeOrAfterTheNumber_IsAccepted(
        string text
    )
    {
        // Act
        var report = await ReadAsync(
            TabularType.Csv,
            text,
            Map<decimal>(c => c
                .Culture(CurrencyCulture("EUR"))
                .TextStyle(NumberTextStyle.Currency)));

        // Assert
        Assert.Equal(12.5m, ValueOf(report));
    }

    [Fact]
    public async Task ImportAsync_CurrencyStyleWithoutTheSymbolOfTheCulture_IsAnInvalidFormat()
    {
        // Act
        var report = await ReadAsync(
            TabularType.Csv,
            "12.50",
            Map<decimal>(c => c
                .Culture(CurrencyCulture("EUR"))
                .TextStyle(NumberTextStyle.Currency)));

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.InvalidFormat, ErrorOf(report));
    }

    /// <summary>The invariant culture with the minus sign U+2212, as some cultures write it.</summary>
    private static CultureInfo MinusSignCulture()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.NegativeSign = "\u2212";

        return culture;
    }

    /// <summary>The invariant culture with a positive sign that is a word.</summary>
    private static CultureInfo PlusWordCulture()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.PositiveSign = "plus";

        return culture;
    }

    /// <summary>The invariant culture with the given currency symbol.</summary>
    private static CultureInfo CurrencyCulture(
        string symbol
    )
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.CurrencySymbol = symbol;

        return culture;
    }
}
