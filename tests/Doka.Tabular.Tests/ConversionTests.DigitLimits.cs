using System.Numerics;
using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>
/// Numbers at the digit limits of their type and numbers with more digits than the stack buffers of the conversion.
/// </summary>
public sealed partial class ConversionTests
{
    [Theory]
    [InlineData("0.0000000000000000000000000001")]
    [InlineData("1E-28")]
    public async Task ImportAsync_DecimalWithTwentyEightDecimalPlaces_IsReadExactly(
        string text
    )
    {
        // Act
        var report = await ReadAsync(TabularType.Csv, text, Map<decimal>(c => c.AllowExponent()));

        // Assert
        Assert.Equal(new decimal(1, 0, 0, false, 28), ValueOf(report));
    }

    [Theory]
    [InlineData("0.00000000000000000000000000001")]
    [InlineData("1E-29")]
    public async Task ImportAsync_DecimalWithTwentyNineDecimalPlaces_IsAPrecisionLoss(
        string text
    )
    {
        // Act
        var report = await ReadAsync(TabularType.Csv, text, Map<decimal>(c => c.AllowExponent()));

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.PrecisionLoss, ErrorOf(report));
    }

    [Fact]
    public async Task ImportAsync_DecimalWithAnExponentUpToTheRange_IsTheWholeNumber()
    {
        // Act
        var report = await ReadAsync(TabularType.Csv, "1E28", Map<decimal>(c => c.AllowExponent()));

        // Assert
        Assert.Equal(decimal.Parse("1E28", NumberStyles.Float, CultureInfo.InvariantCulture), ValueOf(report));
    }

    [Fact]
    public async Task ImportAsync_DecimalWithAnExponentBeyondTheRange_IsARangeError()
    {
        // Act
        var report = await ReadAsync(TabularType.Csv, "1E29", Map<decimal>(c => c.AllowExponent()));

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.OutOfRange, ErrorOf(report));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("0.000")]
    public async Task ImportAsync_DecimalZeroWithSignificantDigitsRounding_IsZero(
        string text
    )
    {
        // Act
        var report = await ReadAsync(TabularType.Csv, text, Map<decimal>(c => c.SignificantDigitsRounding(2)));

        // Assert
        Assert.Equal(0m, ValueOf(report));
    }

    [Fact]
    public async Task ImportAsync_DecimalWithFewerDigitsThanTheSignificantDigitsRounding_IsUnchanged()
    {
        // Act
        var report = await ReadAsync(TabularType.Csv, "-1.25", Map<decimal>(c => c.SignificantDigitsRounding(5)));

        // Assert
        Assert.Equal(-1.25m, ValueOf(report));
    }

    [Fact]
    public async Task ImportAsync_DecimalWithMoreDigitsThanTheSignificantDigitsRounding_IsRounded()
    {
        // Act
        var report = await ReadAsync(TabularType.Csv, "-1.25", Map<decimal>(c => c.SignificantDigitsRounding(2)));

        // Assert
        Assert.Equal(-1.2m, ValueOf(report));
    }

    [Fact]
    public async Task ImportAsync_DoubleWithMoreDigitsThanTheStackBuffer_IsTheNearestDouble()
    {
        // Arrange
        // WHY: 300 fraction digits exceed the stack buffer of the float conversion; the last 1 does not change the
        // nearest double of 0.1.
        var text = "0.1" + new string('0', 298) + "1";

        // Act
        var report = await ReadAsync<double>(TabularType.Csv, text);

        // Assert
        Assert.Equal(0.1, ValueOf(report));
    }

    [Fact]
    public async Task ImportAsync_DoubleWithMoreDigitsThanTheStackBufferBeyondTheRange_IsARangeError()
    {
        // Act
        var report = await ReadAsync<double>(TabularType.Csv, "1" + new string('0', 400));

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.OutOfRange, ErrorOf(report));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExportAsync_BigIntegerWithMoreDigitsThanTheStackBuffer_IsWrittenCompletely(
        bool negative
    )
    {
        // Arrange
        var digits = "1" + new string('0', 98) + new string('7', 101);
        var value = BigInteger.Parse(digits, CultureInfo.InvariantCulture);

        // Act
        var (report, file) = await CsvInstance.ExportAsync(
            [
                new Value<BigInteger>(
                    negative
                        ? -value
                        : value),
            ],
            Map<BigInteger>(),
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(
            negative
                ? "-" + digits
                : digits,
            TestInput.Utf8Text(file!));
    }

    [Fact]
    public async Task ImportAsync_NegativeZeroNumberCellInATextField_IsZeroWithoutSign()
    {
        // Act
        var report = await ReadAsync<string>(TabularType.Excel, -0d);

        // Assert
        Assert.Equal("0", ValueOf(report));
    }

    [Fact]
    public async Task ImportAsync_NegativeNumberCellInATextField_KeepsItsSign()
    {
        // Act
        var report = await ReadAsync<string>(TabularType.Excel, -0.5);

        // Assert
        Assert.Equal("-0.5", ValueOf(report));
    }
}
