namespace Doka.Tabular.Tests;

public sealed partial class NullableSettingTests
{
    [Fact]
    public async Task AllowDecimalPoint_NullableInteger_ReadsAZeroFraction()
    {
        // Arrange
        var map = Map<int?>(c => c.AllowDecimalPoint());

        // Act
        var report = await ReadAsync("42.0", map);

        // Assert
        Assert.Equal(42, ValueOf(report));
    }

    [Fact]
    public async Task AllowDecimalPoint_NotSetOnANullableInteger_RejectsADecimalPoint()
    {
        // Act
        var report = await ReadAsync("42.0", Map<int?>());

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.InvalidFormat, ErrorOf(report));
    }

    [Fact]
    public async Task AllowExponent_NullableDecimal_ReadsAnExponent()
    {
        // Arrange
        var map = Map<decimal?>(c => c.AllowExponent());

        // Act
        var report = await ReadAsync("1e3", map);

        // Assert
        Assert.Equal(1000m, ValueOf(report));
    }

    [Fact]
    public async Task AllowExponent_NotSetOnANullableDecimal_RejectsAnExponent()
    {
        // Act
        var report = await ReadAsync("1e3", Map<decimal?>());

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.InvalidFormat, ErrorOf(report));
    }

    [Fact]
    public async Task TextStyle_PercentOnANullableDecimal_ReadsAPercentText()
    {
        // Arrange
        var map = Map<decimal?>(c => c.TextStyle(NumberTextStyle.Percent));

        // Act
        var report = await ReadAsync("12.5%", map);

        // Assert
        Assert.Equal(0.125m, ValueOf(report));
    }

    [Fact]
    public async Task TextStyle_NotSetOnANullableDecimal_RejectsAPercentText()
    {
        // Act
        var report = await ReadAsync("12.5%", Map<decimal?>());

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.InvalidFormat, ErrorOf(report));
    }

    [Theory]
    [InlineData(MidpointRounding.ToEven, "1.24")]
    [InlineData(MidpointRounding.AwayFromZero, "1.25")]
    public async Task Rounding_NullableDecimal_RoundsToTheDecimalsWithTheMidpointRule(
        MidpointRounding mode,
        string expected
    )
    {
        // Arrange
        var map = Map<decimal?>(c => c.Rounding(2, mode));

        // Act
        var text = await ExportTextAsync(1.245m, map);

        // Assert
        Assert.Equal(expected, text);
    }

    [Fact]
    public void Rounding_NegativeDecimalsOnANullableDecimal_ThrowsArgumentOutOfRangeException()
    {
        // Act
        var exception = Record.Exception(() => Map<decimal?>(c => c.Rounding(-1)));

        // Assert
        Assert.Equal(
            "decimals",
            Assert.IsType<ArgumentOutOfRangeException>(exception)
                .ParamName);
    }

    [Theory]
    [InlineData(MidpointRounding.ToEven, 200)]
    [InlineData(MidpointRounding.ToZero, 100)]
    public async Task SignificantDigitsRounding_NullableDecimal_RoundsToTheDigitsWithTheMidpointRule(
        MidpointRounding mode,
        int expected
    )
    {
        // Arrange
        var map = Map<decimal?>(c => c.SignificantDigitsRounding(1, mode));

        // Act
        var report = await ReadAsync("190", map);

        // Assert
        Assert.Equal(expected, ValueOf(report));
    }

    [Fact]
    public void SignificantDigitsRounding_ZeroDigitsOnANullableDecimal_ThrowsArgumentOutOfRangeException()
    {
        // Act
        var exception = Record.Exception(() => Map<decimal?>(c => c.SignificantDigitsRounding(0)));

        // Assert
        Assert.Equal(
            "digits",
            Assert.IsType<ArgumentOutOfRangeException>(exception)
                .ParamName);
    }

    [Fact]
    public void Build_RoundingOfANullableInteger_IsAConfigurationError()
    {
        // Act
        var exception = Record.Exception(() => Map<int?>(c => c.Rounding(2)));

        // Assert
        var error = Assert.Single(
            Assert.IsType<TabularConfigurationException>(exception)
                .Errors);

        Assert.Contains("Integers do not accept rounding.", error.Message, StringComparison.Ordinal);
    }
}
