using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

public sealed partial class NullableSettingTests
{
    private static readonly DateTimeOffset s_berlinMorning = new(
        2024,
        4,
        1,
        8,
        30,
        0,
        TimeSpan.FromHours(2));

    [Fact]
    public async Task Format_NullableDateOnly_ReadsTheExactFormat()
    {
        // Act
        var report = await ReadAsync("01.04.2024", Map<DateOnly?>(c => c.Format("dd.MM.yyyy")));

        // Assert
        Assert.Equal(new DateOnly(2024, 4, 1), ValueOf(report));
    }

    [Fact]
    public async Task Format_NullableDateOnly_RejectsIsoText()
    {
        // Act
        var report = await ReadAsync("2024-04-01", Map<DateOnly?>(c => c.Format("dd.MM.yyyy")));

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
    }

    [Fact]
    public async Task Rounding_NullableDateOnly_RoundsFromTheCalendarOrigin()
    {
        // Act
        var report = await ReadAsync("0001-01-04", Map<DateOnly?>(c => c.Rounding(TimeSpan.FromDays(2))));

        // Assert
        Assert.Equal(new DateOnly(1, 1, 5), ValueOf(report));
    }

    [Fact]
    public void Rounding_ZeroStepOnANullableDateOnly_ThrowsArgumentOutOfRangeException()
    {
        // Act
        var exception = Record.Exception(() => Map<DateOnly?>(c => c.Rounding(TimeSpan.Zero)));

        // Assert
        Assert.Equal(
            "step",
            Assert.IsType<ArgumentOutOfRangeException>(exception)
                .ParamName);
    }

    [Fact]
    public async Task AllowExcelSerialNumbers_TimeOnly_ReadsAnUnformattedNumber()
    {
        // Act
        var report = await ReadExcelAsync(PlainNumber(0.5), Map<TimeOnly>(c => c.AllowExcelSerialNumbers()));

        // Assert
        Assert.Equal(new TimeOnly(12, 0), ValueOf(report));
    }

    [Fact]
    public async Task AllowExcelSerialNumbers_NotSetOnATimeOnly_RejectsAnUnformattedNumber()
    {
        // Act
        var report = await ReadExcelAsync(PlainNumber(0.5), Map<TimeOnly>());

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
    }

    [Fact]
    public async Task Format_NullableTimeOnly_ReadsTheExactFormat()
    {
        // Act
        var report = await ReadAsync("14.30", Map<TimeOnly?>(c => c.Format("HH.mm")));

        // Assert
        Assert.Equal(new TimeOnly(14, 30), ValueOf(report));
    }

    [Fact]
    public async Task Format_NullableTimeOnly_RejectsIsoText()
    {
        // Act
        var report = await ReadAsync("14:30", Map<TimeOnly?>(c => c.Format("HH.mm")));

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
    }

    [Theory]
    [InlineData(MidpointRounding.ToEven, 124)]
    [InlineData(MidpointRounding.AwayFromZero, 125)]
    public async Task Rounding_NullableTimeOnly_RoundsWithTheMidpointRule(
        MidpointRounding mode,
        int milliseconds
    )
    {
        // Act
        var report = await ReadAsync(
            "10:00:00.1245",
            Map<TimeOnly?>(c => c.Rounding(TimeSpan.FromMilliseconds(1), mode)));

        // Assert
        Assert.Equal(new TimeOnly(10, 0, 0, milliseconds), ValueOf(report));
    }

    [Fact]
    public void Rounding_ZeroStepOnANullableTimeOnly_ThrowsArgumentOutOfRangeException()
    {
        // Act
        var exception = Record.Exception(() => Map<TimeOnly?>(c => c.Rounding(TimeSpan.Zero)));

        // Assert
        Assert.Equal(
            "step",
            Assert.IsType<ArgumentOutOfRangeException>(exception)
                .ParamName);
    }

    [Fact]
    public async Task ShiftInvalidTime_DateTimeInADaylightSavingGap_MovesForwardByTheGap()
    {
        // Arrange
        var map = Map<DateTime>(c => c
            .FileTimeZone(s_berlin)
            .ShiftInvalidTime());

        // Act
        var report = await ReadAsync("2024-03-31T02:30:00", map);

        // Assert
        Assert.Equal(
            new DateTime(
                2024,
                3,
                31,
                1,
                30,
                0,
                DateTimeKind.Utc),
            ValueOf(report));
    }

    [Fact]
    public async Task ShiftInvalidTime_NotSetForADateTimeInADaylightSavingGap_RejectsTheValue()
    {
        // Act
        var report = await ReadAsync("2024-03-31T02:30:00", Map<DateTime>(c => c.FileTimeZone(s_berlin)));

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
    }

    [Fact]
    public async Task AllowExcelSerialNumbers_DateTime_ReadsAnUnformattedNumber()
    {
        // Act
        var report = await ReadExcelAsync(PlainNumber(45383.5), Map<DateTime>(c => c.AllowExcelSerialNumbers()));

        // Assert
        Assert.Equal(new DateTime(2024, 4, 1, 12, 0, 0), ValueOf(report));
    }

    [Fact]
    public async Task AllowExcelSerialNumbers_NotSetOnADateTime_RejectsAnUnformattedNumber()
    {
        // Act
        var report = await ReadExcelAsync(PlainNumber(45383.5), Map<DateTime>());

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.InvalidFormat, ErrorOf(report));
    }

    [Fact]
    public async Task Format_NullableDateTime_ReadsTheExactFormat()
    {
        // Act
        var report = await ReadAsync("01.04.2024 08:30", Map<DateTime?>(c => c.Format("dd.MM.yyyy HH:mm")));

        // Assert
        Assert.Equal(new DateTime(2024, 4, 1, 8, 30, 0), ValueOf(report));
    }

    [Fact]
    public async Task Format_NullableDateTime_RejectsIsoText()
    {
        // Act
        var report = await ReadAsync("2024-04-01T08:30:00", Map<DateTime?>(c => c.Format("dd.MM.yyyy HH:mm")));

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
    }

    [Theory]
    [InlineData(MidpointRounding.ToEven, 0)]
    [InlineData(MidpointRounding.AwayFromZero, 1)]
    public async Task Rounding_NullableDateTime_RoundsWithTheMidpointRule(
        MidpointRounding mode,
        int seconds
    )
    {
        // Act
        var report = await ReadAsync(
            "2024-04-01T08:30:00.5",
            Map<DateTime?>(c => c.Rounding(TimeSpan.FromSeconds(1), mode)));

        // Assert
        Assert.Equal(new DateTime(2024, 4, 1, 8, 30, seconds), ValueOf(report));
    }

    [Fact]
    public void Rounding_ZeroStepOnANullableDateTime_ThrowsArgumentOutOfRangeException()
    {
        // Act
        var exception = Record.Exception(() => Map<DateTime?>(c => c.Rounding(TimeSpan.Zero)));

        // Assert
        Assert.Equal(
            "step",
            Assert.IsType<ArgumentOutOfRangeException>(exception)
                .ParamName);
    }

    [Fact]
    public async Task FileTimeZone_NullableDateTime_ReadsLocalTextAsUtc()
    {
        // Act
        var report = await ReadAsync("2024-04-01T08:30:00", Map<DateTime?>(c => c.FileTimeZone(s_berlin)));

        // Assert
        Assert.Equal(
            new DateTime(
                2024,
                4,
                1,
                6,
                30,
                0,
                DateTimeKind.Utc),
            ValueOf(report));
    }

    [Fact]
    public void FileTimeZone_NullZoneOnANullableDateTime_ThrowsArgumentNullException()
    {
        // Act
        var exception = Record.Exception(() => Map<DateTime?>(c => c.FileTimeZone(null!)));

        // Assert
        Assert.Equal(
            "timeZone",
            Assert.IsType<ArgumentNullException>(exception)
                .ParamName);
    }

    [Theory]
    [InlineData(AmbiguousTimeResolution.Earlier, 0)]
    [InlineData(AmbiguousTimeResolution.Later, 1)]
    public async Task ResolveAmbiguousTime_NullableDateTimeInADaylightSavingOverlap_TakesTheChosenOccurrence(
        AmbiguousTimeResolution resolution,
        int utcHour
    )
    {
        // Arrange
        var map = Map<DateTime?>(c => c
            .FileTimeZone(s_berlin)
            .ResolveAmbiguousTime(resolution));

        // Act
        var report = await ReadAsync("2024-10-27T02:30:00", map);

        // Assert
        Assert.Equal(
            new DateTime(
                2024,
                10,
                27,
                utcHour,
                30,
                0,
                DateTimeKind.Utc),
            ValueOf(report));
    }

    [Fact]
    public async Task ShiftInvalidTime_NullableDateTimeInADaylightSavingGap_MovesForwardByTheGap()
    {
        // Arrange
        var map = Map<DateTime?>(c => c
            .FileTimeZone(s_berlin)
            .ShiftInvalidTime());

        // Act
        var report = await ReadAsync("2024-03-31T02:30:00", map);

        // Assert
        Assert.Equal(
            new DateTime(
                2024,
                3,
                31,
                1,
                30,
                0,
                DateTimeKind.Utc),
            ValueOf(report));
    }

    [Fact]
    public async Task ExcelAsUtc_NullableDateTime_ReadsANativeDateAsUtc()
    {
        // Act
        var report = await ReadExcelAsync(DateNumber(45383.5), Map<DateTime?>(c => c.ExcelAsUtc()));

        // Assert
        Assert.Equal(
            new DateTime(
                2024,
                4,
                1,
                12,
                0,
                0,
                DateTimeKind.Utc),
            ValueOf(report));
    }

    [Fact]
    public async Task ExcelAsUtc_NotSetOnANullableDateTime_ReadsANativeDateWithoutZone()
    {
        // Act
        var report = await ReadExcelAsync(DateNumber(45383.5), Map<DateTime?>());

        // Assert
        Assert.Equal(DateTimeKind.Unspecified, ValueOf(report)!.Value.Kind);
    }

    [Fact]
    public async Task AllowExcelSerialNumbers_NullableDateTime_ReadsAnUnformattedNumber()
    {
        // Act
        var report = await ReadExcelAsync(PlainNumber(45383.5), Map<DateTime?>(c => c.AllowExcelSerialNumbers()));

        // Assert
        Assert.Equal(new DateTime(2024, 4, 1, 12, 0, 0), ValueOf(report));
    }

    [Fact]
    public async Task Format_NullableDateTimeOffset_ReadsTheExactFormat()
    {
        // Act
        var report = await ReadAsync(
            "01.04.2024 08:30 +02:00",
            Map<DateTimeOffset?>(c => c.Format("dd.MM.yyyy HH:mm zzz")));

        // Assert
        Assert.Equal(s_berlinMorning, ValueOf(report));
    }

    [Fact]
    public async Task Format_NullableDateTimeOffset_RejectsIsoText()
    {
        // Act
        var report = await ReadAsync(
            "2024-04-01T08:30:00+02:00",
            Map<DateTimeOffset?>(c => c.Format("dd.MM.yyyy HH:mm zzz")));

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
    }

    [Theory]
    [InlineData(MidpointRounding.ToEven, 0)]
    [InlineData(MidpointRounding.AwayFromZero, 1)]
    public async Task Rounding_NullableDateTimeOffset_RoundsWithTheMidpointRule(
        MidpointRounding mode,
        int seconds
    )
    {
        // Act
        var report = await ReadAsync(
            "2024-04-01T08:30:00.5+02:00",
            Map<DateTimeOffset?>(c => c.Rounding(TimeSpan.FromSeconds(1), mode)));

        // Assert
        Assert.Equal(s_berlinMorning.AddSeconds(seconds), ValueOf(report));
    }

    [Fact]
    public void Rounding_ZeroStepOnANullableDateTimeOffset_ThrowsArgumentOutOfRangeException()
    {
        // Act
        var exception = Record.Exception(() => Map<DateTimeOffset?>(c => c.Rounding(TimeSpan.Zero)));

        // Assert
        Assert.Equal(
            "step",
            Assert.IsType<ArgumentOutOfRangeException>(exception)
                .ParamName);
    }

    [Fact]
    public async Task FileTimeZone_NullableDateTimeOffset_ResolvesLocalText()
    {
        // Act
        var report = await ReadAsync("2024-04-01T08:30:00", Map<DateTimeOffset?>(c => c.FileTimeZone(s_berlin)));

        // Assert
        Assert.Equal(s_berlinMorning, ValueOf(report));
    }

    [Fact]
    public async Task FileTimeZone_NotSetOnANullableDateTimeOffset_RejectsLocalText()
    {
        // Act
        var report = await ReadAsync("2024-04-01T08:30:00", Map<DateTimeOffset?>());

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
    }

    [Fact]
    public async Task FileTimeZoneFrom_NullableDateTimeOffset_ResolvesEachRowInTheZoneOfItsColumn()
    {
        // Arrange
        var map = TabularMap
            .For<Zoned>()
            .Column(x => x.Zone, index: 0, key: ColumnKey.Create("zone"))
            .Column(x => x.Time, index: 1, configure: c => c.FileTimeZoneFrom(ColumnKey.Create("zone")))
            .Build();

        // Act
        var report = await CsvInstance.ImportAsync(
            TestInput.Utf8("Europe/Berlin,2024-04-01T08:30:00\nAsia/Tokyo,2024-04-01T08:30:00"),
            map,
            Token);

        // Assert
        Assert.Equal(
            [TimeSpan.FromHours(2), TimeSpan.FromHours(9)],
            report.Items!.Select(item => item.Time!.Value.Offset));
    }

    [Fact]
    public void FileTimeZoneFrom_NullKeyOnANullableDateTimeOffset_ThrowsArgumentNullException()
    {
        // Act
        var exception = Record.Exception(() => Map<DateTimeOffset?>(c => c.FileTimeZoneFrom(null!)));

        // Assert
        Assert.Equal(
            "zoneColumn",
            Assert.IsType<ArgumentNullException>(exception)
                .ParamName);
    }

    [Theory]
    [InlineData(AmbiguousTimeResolution.Earlier, 2)]
    [InlineData(AmbiguousTimeResolution.Later, 1)]
    public async Task ResolveAmbiguousTime_NullableDateTimeOffsetInADaylightSavingOverlap_TakesTheChosenOffset(
        AmbiguousTimeResolution resolution,
        int offsetHours
    )
    {
        // Arrange
        var map = Map<DateTimeOffset?>(c => c
            .FileTimeZone(s_berlin)
            .ResolveAmbiguousTime(resolution));

        // Act
        var report = await ReadAsync("2024-10-27T02:30:00", map);

        // Assert
        Assert.Equal(TimeSpan.FromHours(offsetHours), ValueOf(report)!.Value.Offset);
    }

    [Fact]
    public async Task ShiftInvalidTime_NullableDateTimeOffsetInADaylightSavingGap_MovesForwardByTheGap()
    {
        // Arrange
        var map = Map<DateTimeOffset?>(c => c
            .FileTimeZone(s_berlin)
            .ShiftInvalidTime());

        // Act
        var report = await ReadAsync("2024-03-31T02:30:00", map);

        // Assert
        Assert.Equal(
            new DateTimeOffset(
                2024,
                3,
                31,
                3,
                30,
                0,
                TimeSpan.FromHours(2)),
            ValueOf(report));
    }

    [Fact]
    public async Task Format_NullableTimeSpan_ReadsTheExactFormat()
    {
        // Act
        var report = await ReadAsync("1.02:03", Map<TimeSpan?>(c => c.Format(@"d\.hh\:mm")));

        // Assert
        Assert.Equal(new TimeSpan(1, 2, 3, 0), ValueOf(report));
    }

    [Fact]
    public async Task Format_NullableTimeSpan_RejectsTheDefaultText()
    {
        // Act
        var report = await ReadAsync("1.02:03:00", Map<TimeSpan?>(c => c.Format(@"d\.hh\:mm")));

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
    }

    [Theory]
    [InlineData(MidpointRounding.ToEven, 2)]
    [InlineData(MidpointRounding.AwayFromZero, 3)]
    public async Task Rounding_NullableTimeSpan_RoundsWithTheMidpointRule(
        MidpointRounding mode,
        int seconds
    )
    {
        // Act
        var report = await ReadAsync("00:00:02.5", Map<TimeSpan?>(c => c.Rounding(TimeSpan.FromSeconds(1), mode)));

        // Assert
        Assert.Equal(TimeSpan.FromSeconds(seconds), ValueOf(report));
    }

    [Fact]
    public void Rounding_ZeroStepOnANullableTimeSpan_ThrowsArgumentOutOfRangeException()
    {
        // Act
        var exception = Record.Exception(() => Map<TimeSpan?>(c => c.Rounding(TimeSpan.Zero)));

        // Assert
        Assert.Equal(
            "step",
            Assert.IsType<ArgumentOutOfRangeException>(exception)
                .ParamName);
    }

    [Fact]
    public async Task ExcelDuration_NullableTimeSpan_ReadsANumberInTheChosenUnit()
    {
        // Act
        var report = await ReadExcelAsync(
            PlainNumber(27),
            Map<TimeSpan?>(c => c.ExcelDuration(ExcelDurationUnit.Hours)));

        // Assert
        Assert.Equal(TimeSpan.FromHours(27), ValueOf(report));
    }

    [Fact]
    public async Task ExcelDuration_NotSetOnANullableTimeSpan_ReadsANumberAsDays()
    {
        // Act
        var report = await ReadExcelAsync(PlainNumber(27), Map<TimeSpan?>());

        // Assert
        Assert.Equal(TimeSpan.FromDays(27), ValueOf(report));
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public sealed record Zoned(
        string Zone,
        DateTimeOffset? Time
    );
}
