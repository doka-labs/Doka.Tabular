using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>
/// Serial numbers and rounded timestamps at the edges of the calendar: beyond the tick range, at the last tick, before
/// the fictitious 1900-02-29, and texts and formats longer than the conversion buffer.
/// </summary>
public sealed partial class TimeTests
{
    private const double LastSerialDay = 2_958_465;

    private static readonly DateTime s_lastDay = new(9999, 12, 31, 23, 59, 59);

    [Theory]
    [InlineData(2e8)]
    [InlineData(1e20)]
    public async Task ImportAsync_NativeDateTimeBeyondTheTickRange_IsARangeError(
        double serial
    )
    {
        // Act
        var report = await ReadAsync<DateTime>(null, null, null, Serial(serial));

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Conversion.OutOfRange, error.Code);
        Assert.Equal("The serial number is not a valid Excel date.", error.Message);
    }

    [Fact]
    public async Task ImportAsync_NativeDateTimeOnTheLastDay_IsTheLastDay()
    {
        // Act
        var report = await ReadAsync<DateTime>(null, null, null, Serial(LastSerialDay));

        // Assert
        Assert.Equal(new DateTime(9999, 12, 31), ValueOf(report));
    }

    [Theory]
    [InlineData(60)]
    [InlineData(LastSerialDay + 1)]
    public async Task ImportAsync_NativeDateTimeOutsideTheCalendarWithFileZoneAndRounding_IsARangeError(
        double serial
    )
    {
        // Arrange
        // WHY: 60 is the 1900-02-29 that Excel counts but the calendar does not have; the day after the last day is
        // 10000-01-01.
        var map = Map<DateTime>(c => c
            .FileTimeZone(TimeZoneInfo.Utc)
            .Rounding(TimeSpan.FromSeconds(1)));

        // Act
        var report = await ReadAsync(null, map, null, Serial(serial));

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Conversion.OutOfRange, error.Code);
        Assert.Equal("The serial number is not a valid Excel date.", error.Message);
    }

    [Fact]
    public async Task ImportAsync_NativeDateTimeAfterTheFictitiousLeapDayWithFileZoneAndRounding_IsTheFirstOfMarch()
    {
        // Arrange
        var map = Map<DateTime>(c => c
            .FileTimeZone(TimeZoneInfo.Utc)
            .Rounding(TimeSpan.FromSeconds(1)));

        // Act
        var report = await ReadAsync(null, map, null, Serial(61));

        // Assert
        var value = ValueOf(report);
        Assert.Equal(new DateTime(1900, 3, 1), value);
        Assert.Equal(DateTimeKind.Utc, value.Kind);
    }

    [Fact]
    public async Task ImportAsync_NativeDateTimeRoundedPastTheLastTick_IsARangeError()
    {
        // Arrange
        // WHY: 0.999999 of a day is 23:59:59.9136; the nearest second is 10000-01-01.
        var map = Map<DateTime>(c => c.Rounding(TimeSpan.FromSeconds(1)));

        // Act
        var report = await ReadAsync(null, map, null, Serial(LastSerialDay + 0.999999));

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Conversion.OutOfRange, error.Code);
    }

    [Fact]
    public async Task ImportAsync_NativeDateTimeRoundedTowardZeroOnTheLastDay_StaysOnTheLastDay()
    {
        // Arrange
        var map = Map<DateTime>(c => c.Rounding(TimeSpan.FromSeconds(1), MidpointRounding.ToZero));

        // Act
        var report = await ReadAsync(null, map, null, Serial(LastSerialDay + 0.999999));

        // Assert
        Assert.Equal(s_lastDay, ValueOf(report));
    }

    [Theory]
    [InlineData(1900, 1, 15, "15")]
    [InlineData(1900, 2, 28, "59")]
    [InlineData(1900, 3, 1, "61")]
    public async Task ExportAsync_NativeDateAroundTheFictitiousLeapDay_IsTheSerialNumberOfExcel(
        int year,
        int month,
        int day,
        string expected
    )
    {
        // Act
        var (report, file) = await ExcelInstance.Format.ExportAsync(
            [new Value<DateOnly>(1, new DateOnly(year, month, day))],
            Map<DateOnly>(),
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(expected, Cells(TabularType.Excel, file!)[0][1]);
    }

    [Fact]
    public async Task ExportAsync_DateTimeRoundedPastTheLastTick_IsARangeError()
    {
        // Act
        var (report, text) = await ExportTextAsync(
            DateTime.MaxValue,
            Map<DateTime>(c => c.Rounding(TimeSpan.FromSeconds(1))));

        // Assert
        var error = report.FatalError ?? Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Conversion.OutOfRange, error.Code);
        Assert.Equal("Rounding exceeds the supported range.", error.Message);
        Assert.Null(text);
    }

    [Fact]
    public async Task ExportAsync_DateTimeRoundedTowardZeroAtTheLastTick_IsTheLastSecond()
    {
        // Act
        var (_, text) = await ExportTextAsync(
            DateTime.MaxValue,
            Map<DateTime>(c => c.Rounding(TimeSpan.FromSeconds(1), MidpointRounding.ToZero)));

        // Assert
        Assert.Equal("9999-12-31T23:59:59", text);
    }

    [Fact]
    public async Task ExportAsync_UtcDateTimeOfAFileZoneRoundedPastTheLastTick_IsARangeError()
    {
        // Arrange
        var map = Map<DateTime>(c => c
            .FileTimeZone(TimeZoneInfo.Utc)
            .Rounding(TimeSpan.FromSeconds(1)));

        // Act
        var (report, text) = await ExportTextAsync(DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc), map);

        // Assert
        var error = report.FatalError ?? Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Conversion.OutOfRange, error.Code);
        Assert.Equal("Rounding exceeds the supported range.", error.Message);
        Assert.Null(text);
    }

    [Fact]
    public async Task ExportAsync_UtcDateTimeOfAFileZoneRoundedTowardZeroAtTheLastTick_IsTheLastSecond()
    {
        // Arrange
        var map = Map<DateTime>(c => c
            .FileTimeZone(TimeZoneInfo.Utc)
            .Rounding(TimeSpan.FromSeconds(1), MidpointRounding.ToZero));

        // Act
        var (_, text) = await ExportTextAsync(DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc), map);

        // Assert
        Assert.Equal("9999-12-31T23:59:59", text);
    }

    [Theory]
    [InlineData("9999-12-31T23:59:59.9+01:00", "00:00:01", MidpointRounding.ToEven)]
    [InlineData("0001-01-01T00:10:00-01:00", "1.00:00:00", MidpointRounding.ToZero)]
    public async Task ImportAsync_DateTimeOffsetWhoseRoundedLocalTimeLeavesTheCalendar_IsARangeError(
        string text,
        string step,
        MidpointRounding mode
    )
    {
        // Arrange
        // WHY: The instant is rounded on the UTC axis inside the range; only the local time at the offset of the
        // text lies beyond 9999-12-31 or before 0001-01-01.
        var map = Map<DateTimeOffset>(c => c.Rounding(TimeSpan.Parse(step, CultureInfo.InvariantCulture), mode));

        // Act
        var report = await ReadAsync(text, map, null, null);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Conversion.OutOfRange, error.Code);
        Assert.Equal("The timestamp is outside the supported range.", error.Message);
    }

    [Fact]
    public async Task ImportAsync_DateTimeOffsetRoundedTowardZeroOnTheLastDay_KeepsItsOffset()
    {
        // Arrange
        var map = Map<DateTimeOffset>(c => c.Rounding(TimeSpan.FromSeconds(1), MidpointRounding.ToZero));

        // Act
        var report = await ReadAsync("9999-12-31T23:59:59.9+01:00", map, null, null);

        // Assert
        var value = ValueOf(report);
        Assert.Equal(s_lastDay, value.DateTime);
        Assert.Equal(TimeSpan.FromHours(1), value.Offset);
    }

    [Fact]
    public async Task ExportAsync_DateTimeOffsetRoundedBeforeTheFirstDayAtItsOffset_IsARangeError()
    {
        // Arrange
        var value = new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0).AddMilliseconds(400), TimeSpan.FromHours(-1));
        var map = Map<DateTimeOffset>(c => c.Rounding(TimeSpan.FromDays(1), MidpointRounding.ToZero));

        // Act
        var (report, text) = await ExportTextAsync(value, map);

        // Assert
        var error = report.FatalError ?? Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Conversion.OutOfRange, error.Code);
        Assert.Equal("Rounding exceeds the range of DateTimeOffset.", error.Message);
        Assert.Null(text);
    }

    [Fact]
    public async Task ExportAsync_DateTimeOffsetRoundedOnTheFirstDayAtItsOffset_IsWritten()
    {
        // Arrange
        var value = new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0).AddMilliseconds(400), TimeSpan.FromHours(-1));
        var map = Map<DateTimeOffset>(c => c.Rounding(TimeSpan.FromSeconds(1), MidpointRounding.ToZero));

        // Act
        var (_, text) = await ExportTextAsync(value, map);

        // Assert
        Assert.Equal("0001-01-01T00:00:00-01:00", text);
    }

    [Fact]
    public async Task ExportAsync_DateTimeOffsetFormatLongerThanTheConversionBuffer_IsWrittenCompletely()
    {
        // Arrange
        var literal = new string('x', 600);
        var map = Map<DateTimeOffset>(c => c.Format($"yyyy-MM-dd'T'HH:mm:sszzz'{literal}'"));

        // Act
        var (_, text) = await ExportTextAsync(s_offsetValue, map);

        // Assert
        Assert.Equal("2024-04-01T14:30:00+02:00" + literal, text);
    }

    [Fact]
    public async Task ImportAsync_DateOnlyUnderACulturePatternWithAQuotedLiteral_ReadsTheDate()
    {
        // Arrange
        var culture = (CultureInfo)CultureInfo
            .GetCultureInfo("de-DE")
            .Clone();

        culture.DateTimeFormat.ShortDatePattern = "dd.MM.yyyy' Tag'";

        // Act
        var report = await ReadAsync<DateOnly>("01.04.2024 Tag", null, culture, null);

        // Assert
        Assert.Equal(new DateOnly(2024, 4, 1), ValueOf(report));
    }

    [Fact]
    public async Task ImportAsync_DateOnlyUnderACulturePatternWithAnUnterminatedLiteral_IsAFormatError()
    {
        // Arrange
        // WHY: The unterminated literal runs to the end of the pattern and hides the year, so the short date pattern
        // is incomplete; reading it must reject the text instead of failing on the pattern.
        var culture = (CultureInfo)CultureInfo
            .GetCultureInfo("de-DE")
            .Clone();

        culture.DateTimeFormat.ShortDatePattern = "dd.MM.' yyyy";

        // Act
        var report = await ReadAsync<DateOnly>("01.04. 2024", null, culture, null);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Conversion.InvalidFormat, error.Code);
    }
}
