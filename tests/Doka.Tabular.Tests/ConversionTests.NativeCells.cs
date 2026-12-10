using System.Collections.ObjectModel;
using System.Numerics;
using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>Excel cells of another kind than the field type, whole numbers beyond fixed sizes, and native rounding.</summary>
public sealed partial class ConversionTests
{
    public static TheoryData<string, object?, object> ExcelTextCells => new()
    {
        { "bool", "true", true },
        { "int", "42", 42 },
        { "decimal", "1.25", 1.25m },
        { "double", "0.5", 0.5d },
        { "dateOnly", "2024-04-01", new DateOnly(2024, 4, 1) },
        { "dateTime", "2024-04-01T08:30:00", new DateTime(2024, 4, 1, 8, 30, 0) },
        { "timeOnly", "08:30", new TimeOnly(8, 30) },
        { "timeSpan", "1:30", new TimeSpan(1, 30, 0) },
    };

    public static TheoryData<string> NumericAndTimeKinds =>
    [
        "int", "decimal", "double", "enum", "dateOnly", "dateTime", "timeOnly", "timeSpan",
    ];

    [Fact]
    public async Task ImportAsync_BigIntegerFromANativeWholeNumber_IsTheExactNumber()
    {
        // Act
        var report = await ReadAsync<BigInteger>(TabularType.Excel, 1e20);

        // Assert
        Assert.Equal(BigInteger.Pow(10, 20), ValueOf(report));
    }

    [Fact]
    public async Task ImportAsync_BigIntegerFromANativeFraction_IsAnInvalidFormat()
    {
        // Act
        var report = await ReadAsync<BigInteger>(TabularType.Excel, 1.5);

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.InvalidFormat, ErrorOf(report));
    }

    [Fact]
    public async Task ImportAsync_BigIntegerWithADecimalPoint_IsAnInvalidFormatByDefault()
    {
        // Act
        var report = await ReadAsync<BigInteger>(TabularType.Csv, "12.0");

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.InvalidFormat, ErrorOf(report));
    }

    [Fact]
    public async Task ImportAsync_BigIntegerWithADecimalPoint_IsReadWhenAllowed()
    {
        // Act
        var report = await ReadAsync(TabularType.Csv, "12.0", Map<BigInteger>(c => c.AllowDecimalPoint()));

        // Assert
        Assert.Equal(new BigInteger(12), ValueOf(report));
    }

    [Fact]
    public async Task ImportAsync_BigIntegerThatIsNoNumber_IsAnInvalidFormat()
    {
        // Act
        var report = await ReadAsync<BigInteger>(TabularType.Csv, "12a");

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.InvalidFormat, ErrorOf(report));
    }

    [Fact]
    public async Task ExportAsync_BigIntegerWithMoreDigitsThanTheFirstBuffer_IsWrittenCompletely()
    {
        // Arrange
        var value = BigInteger.Parse(new string('9', 80), CultureInfo.InvariantCulture);

        // Act
        var (_, file) = await CsvInstance.ExportAsync([new Value<BigInteger>(value)], Map<BigInteger>(), Token);

        // Assert
        Assert.Equal(new string('9', 80), TestInput.Utf8Text(file!));
    }

    [Theory]
    [InlineData(1e17, 100000000000000000L)]
    [InlineData(-9.2233720368547758e18, long.MinValue)]
    public async Task ImportAsync_LongFromANativeNumberBeyondTwoToThe53_IsTheExactNumber(
        double cell,
        long expected
    )
    {
        // Act
        var report = await ReadAsync<long>(TabularType.Excel, cell);

        // Assert
        Assert.Equal(expected, ValueOf(report));
    }

    [Fact]
    public async Task ImportAsync_LongFromANativeNumberBeyondItsRange_IsOutOfRange()
    {
        // Act
        var report = await ReadAsync<long>(TabularType.Excel, 1e19);

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.OutOfRange, ErrorOf(report));
    }

    [Theory]
    [InlineData(true, 1d)]
    [InlineData(false, 0d)]
    public async Task ImportAsync_BooleanFromANativeOneOrZero_IsTheBoolean(
        bool expected,
        double cell
    )
    {
        // Act
        var report = await ReadAsync<bool>(TabularType.Excel, cell);

        // Assert
        Assert.Equal(expected, ValueOf(report));
    }

    [Fact]
    public async Task ImportAsync_BooleanFromAnotherNativeNumber_IsAnInvalidFormat()
    {
        // Act
        var report = await ReadAsync<bool>(TabularType.Excel, 2d);

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.InvalidFormat, ErrorOf(report));
    }

    [Theory]
    [MemberData(nameof(ExcelTextCells))]
    public async Task ImportAsync_ExcelTextCellOfANativeType_IsReadAsText(
        string kind,
        object? cell,
        object expected
    )
    {
        // Act
        object value = kind switch
        {
            "bool" => ValueOf(await ReadAsync<bool>(TabularType.Excel, cell)),
            "int" => ValueOf(await ReadAsync<int>(TabularType.Excel, cell)),
            "decimal" => ValueOf(await ReadAsync<decimal>(TabularType.Excel, cell)),
            "double" => ValueOf(await ReadAsync<double>(TabularType.Excel, cell)),
            "dateOnly" => ValueOf(await ReadAsync<DateOnly>(TabularType.Excel, cell)),
            "dateTime" => ValueOf(await ReadAsync<DateTime>(TabularType.Excel, cell)),
            "timeOnly" => ValueOf(await ReadAsync<TimeOnly>(TabularType.Excel, cell)),
            _ => ValueOf(await ReadAsync<TimeSpan>(TabularType.Excel, cell)),
        };

        // Assert
        Assert.Equal(expected, value);
    }

    [Theory]
    [MemberData(nameof(NumericAndTimeKinds))]
    public async Task ImportAsync_ExcelBooleanCellOfANumberOrTime_IsAnUnsupportedValue(
        string kind
    )
    {
        // Act
        var code = kind switch
        {
            "int" => ErrorOf(await ReadAsync<int>(TabularType.Excel, true)),
            "decimal" => ErrorOf(await ReadAsync<decimal>(TabularType.Excel, true)),
            "double" => ErrorOf(await ReadAsync<double>(TabularType.Excel, true)),
            "enum" => ErrorOf(await ReadAsync<DayOfWeek>(TabularType.Excel, true)),
            "dateOnly" => ErrorOf(await ReadAsync<DateOnly>(TabularType.Excel, true)),
            "dateTime" => ErrorOf(await ReadAsync<DateTime>(TabularType.Excel, true)),
            "timeOnly" => ErrorOf(await ReadAsync<TimeOnly>(TabularType.Excel, true)),
            _ => ErrorOf(await ReadAsync<TimeSpan>(TabularType.Excel, true)),
        };

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.UnsupportedValue, code);
    }

    [Fact]
    public async Task ImportAsync_ExcelBooleanCellOfAGuid_IsAnUnsupportedValue()
    {
        // Act
        var report = await ReadAsync<Guid>(TabularType.Excel, true);

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.UnsupportedValue, ErrorOf(report));
    }

    [Fact]
    public async Task ImportAsync_ExcelBooleanCellOfAString_IsItsExcelText()
    {
        // Act
        var report = await ReadAsync<string>(TabularType.Excel, true);

        // Assert
        Assert.Equal("TRUE", ValueOf(report));
    }

    [Fact]
    public async Task ImportAsync_NativeNumberOfAString_IsItsRoundTripText()
    {
        // Act
        var report = await ReadAsync<string>(TabularType.Excel, 12.5);

        // Assert
        Assert.Equal("12.5", ValueOf(report));
    }

    [Fact]
    public async Task ImportAsync_NativeNumberWithDecimalRounding_RoundsTheExactBinaryValue()
    {
        // Act
        var report = await ReadAsync(TabularType.Excel, 2.675, Map<double>(c => c.Rounding(2)));

        // Assert
        // WHY: The double nearest to 2.675 lies below it, so its exact value rounds down instead of to the even 2.68.
        Assert.Equal(2.67, ValueOf(report));
    }

    [Fact]
    public async Task ImportAsync_FloatingTextThatIsNoNumber_IsAnInvalidFormat()
    {
        // Act
        var report = await ReadAsync<double>(TabularType.Csv, "1.5x");

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.InvalidFormat, ErrorOf(report));
    }

    [Fact]
    public async Task ExportAsync_NativeDecimalRoundingBeyondTheRange_FailsTheExport()
    {
        // Act
        var report = await ExcelInstance.ExportAsync(
            [new Value<decimal>(decimal.MaxValue)],
            Map<decimal>(c => c.SignificantDigitsRounding(1)),
            new MemoryStream(),
            Token);

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.OutOfRange, (report.FatalError ?? Assert.Single(report.Errors)).Code);
    }

    [Fact]
    public async Task ExportAsync_TranslationsOfAnotherDictionaryType_AreUsed()
    {
        // Arrange
        var translations = new ReadOnlyDictionary<string, string>(
            new SortedDictionary<string, string>(StringComparer.Ordinal)
            {
                ["t"] = "Ja",
                ["f"] = "Nein",
            });

        // Act
        var (_, file) = await CsvInstance.ExportAsync(
            s_flagRows,
            s_translatedFlags,
            new CsvExportOptions { Translations = translations },
            Token);

        // Assert
        Assert.Equal([["1", "Ja"], ["2", "Nein"], ["3", ""]], Cells(TabularType.Csv, file!));
    }
}
