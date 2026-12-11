using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>
/// Standard and incomplete formats, lossy formats on export, culture input of times, bare numbers as durations, and
/// values the Excel date system cannot hold.
/// </summary>
public sealed partial class TimeTests
{
    private static readonly DateTime s_morning = new(2024, 4, 1, 8, 30, 15);

    public static TheoryData<string> DateTimeStandardFormats => ["D", "f", "F", "g", "G"];

    [Theory]
    [MemberData(nameof(DateTimeStandardFormats))]
    public async Task ExportAsync_StandardFormatOfTheCulture_ReadsBackToTheWrittenValue(
        string format
    )
    {
        // Arrange
        var map = Map<DateTime>(c => c
            .Format(format)
            .Culture(s_german));

        var expected = DateTime.Parse(s_morning.ToString(format, s_german), s_german);

        // Act
        // WHY: The round trip of the own output is the checked contract, so export and reimport form one action.
        var (_, text) = await ExportTextAsync(expected, map);
        var report = await ReadAsync(text, map, null, null);

        // Assert
        Assert.Equal(s_morning.ToString(format, s_german), text);
        Assert.Equal(expected, ValueOf(report));
    }

    [Fact]
    public async Task ExportAsync_LongTimeStandardFormatOfTheCulture_ReadsBackToTheWrittenValue()
    {
        // Arrange
        var map = Map<TimeOnly>(c => c
            .Format("T")
            .Culture(s_german));

        // Act
        // WHY: The round trip of the own output is the checked contract, so export and reimport form one action.
        var (_, text) = await ExportTextAsync(new TimeOnly(8, 30, 15), map);
        var report = await ReadAsync(text, map, null, null);

        // Assert
        Assert.Equal("08:30:15", text);
        Assert.Equal(new TimeOnly(8, 30, 15), ValueOf(report));
    }

    [Fact]
    public async Task ExportAsync_LongDateStandardFormatOfADate_ReadsBackToTheWrittenValue()
    {
        // Arrange
        var map = Map<DateOnly>(c => c
            .Format("D")
            .Culture(s_german));

        // Act
        // WHY: The round trip of the own output is the checked contract, so export and reimport form one action.
        var (_, text) = await ExportTextAsync(new DateOnly(2024, 4, 1), map);
        var report = await ReadAsync(text, map, null, null);

        // Assert
        Assert.Equal(new DateOnly(2024, 4, 1).ToString("D", s_german), text);
        Assert.Equal(new DateOnly(2024, 4, 1), ValueOf(report));
    }

    [Theory]
    [InlineData("date", "M", "This standard format does not describe a complete date.")]
    [InlineData("dateTime", "M", "This standard format does not describe a complete date.")]
    [InlineData("dateTime", "dd.MM.yyyy hh:mm", "A 12-hour format needs the AM/PM designator tt.")]
    [InlineData("time", "mm:ss", "The format must contain the hour.")]
    public void Build_FormatThatCannotDescribeTheValue_IsAConfigurationError(
        string kind,
        string format,
        string message
    )
    {
        // Act
        var exception = Record.Exception(() =>
        {
            _ = kind switch
            {
                "date" => (object)Map<DateOnly>(c => c.Format(format)),
                "dateTime" => Map<DateTime>(c => c.Format(format)),
                _ => Map<TimeOnly>(c => c.Format(format)),
            };
        });

        // Assert
        Assert.Contains(
            Assert.IsType<TabularConfigurationException>(exception)
                .Errors,
            error => error.Message.Contains(message, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ExportAsync_DateTimeFormatThatDropsSeconds_IsAPrecisionLoss()
    {
        // Act
        var (report, _) = await ExportTextAsync(s_morning, Map<DateTime>(c => c.Format("yyyy-MM-dd HH:mm")));

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.PrecisionLoss, report.FatalError?.Code);
    }

    [Fact]
    public async Task ExportAsync_DateTimeFormatThatKeepsEveryPart_IsWritten()
    {
        // Act
        var (_, text) = await ExportTextAsync(s_morning, Map<DateTime>(c => c.Format("yyyy-MM-dd HH:mm:ss")));

        // Assert
        Assert.Equal("2024-04-01 08:30:15", text);
    }

    [Fact]
    public async Task ExportAsync_DateTimeOffsetFormatThatDropsSeconds_IsAPrecisionLoss()
    {
        // Act
        var (report, _) = await ExportTextAsync(
            s_offsetValue.AddSeconds(15),
            Map<DateTimeOffset>(c => c.Format("yyyy-MM-dd HH:mm zzz")));

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.PrecisionLoss, report.FatalError?.Code);
    }

    [Fact]
    public async Task ExportAsync_TimeOnlyFormatThatDropsSeconds_IsAPrecisionLoss()
    {
        // Act
        var (report, _) = await ExportTextAsync(new TimeOnly(8, 30, 15), Map<TimeOnly>(c => c.Format("HH:mm")));

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.PrecisionLoss, report.FatalError?.Code);
    }

    [Fact]
    public async Task ExportAsync_DateTimeOffsetFormatWithoutOffsetAndWithoutFileZone_IsAnInvalidFormat()
    {
        // Act
        var (report, _) = await ExportTextAsync(s_offsetValue, Map<DateTimeOffset>(c => c.Format("yyyy-MM-dd HH:mm")));

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.InvalidFormat, report.FatalError?.Code);
    }

    [Fact]
    public async Task ImportAsync_DateTimeOffsetCultureTextWithFileZone_TakesTheOffsetOfTheZone()
    {
        // Act
        var report = await ReadAsync(
            "01.04.2024 14:30",
            Map<DateTimeOffset>(c => c.FileTimeZone(s_berlin)),
            s_german,
            null);

        // Assert
        Assert.Equal(s_offsetValue, ValueOf(report));
    }

    [Fact]
    public async Task ImportAsync_DateTimeOffsetFromANativeNumber_IsAnUnsupportedValue()
    {
        // Act
        var report = await ReadAsync<DateTimeOffset>(null, null, null, Serial(45383.5));

        // Assert
        Assert.Equal(
            TabularErrorCodes.Conversion.UnsupportedValue,
            Assert.Single(report.Errors)
                .Code);
    }

    [Theory]
    [InlineData("2.30 nachm.", 14, 30, 0)]
    [InlineData("2.30.15 vorm.", 2, 30, 15)]
    public async Task ImportAsync_TimeOnlyInAPatternOfTheCulture_IsRead(
        string text,
        int hour,
        int minute,
        int second
    )
    {
        // Act
        var report = await ReadAsync<TimeOnly>(text, null, TwelveHourCulture(), null);

        // Assert
        Assert.Equal(new TimeOnly(hour, minute, second), ValueOf(report));
    }

    [Fact]
    public async Task ImportAsync_TimeOnlyInNeitherIsoNorTheCulturePattern_IsRejected()
    {
        // Act
        var report = await ReadAsync<TimeOnly>("2:30 nachm.", null, TwelveHourCulture(), null);

        // Assert
        Assert.Equal(
            TabularErrorCodes.Conversion.InvalidFormat,
            Assert.Single(report.Errors)
                .Code);
    }

    [Fact]
    public async Task ImportAsync_TimeOnlyThatDoesNotMatchItsFormat_IsRejected()
    {
        // Act
        var report = await ReadAsync("14:30", Map<TimeOnly>(c => c.Format("HH.mm")), null, null);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Empty(report.Items!);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ExportAsync_TimeOnlyRoundedPastMidnight_IsOutOfRange(
        TabularType type
    )
    {
        // Act
        var report = await Export.ExportAsync(
            [new Value<TimeOnly>(1, new TimeOnly(23, 59, 59, 900))],
            Map<TimeOnly>(c => c.Rounding(TimeSpan.FromSeconds(1))),
            new MemoryStream(),
            type,
            new TabularExportOptions(),
            Token);

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.OutOfRange, report.FatalError?.Code);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ExportAsync_TimeOnlyRoundedBeforeMidnight_IsWrittenRounded(
        TabularType type
    )
    {
        // Act
        var (_, file) = await Export.ExportAsync(
            [new Value<TimeOnly>(1, new TimeOnly(23, 59, 58, 900))],
            Map<TimeOnly>(c => c.Rounding(TimeSpan.FromSeconds(1))),
            type,
            Token);

        var report = await Import.ImportAsync(file!, type, Map<TimeOnly>(), Token);

        // Assert
        Assert.Equal(new TimeOnly(23, 59, 59), ValueOf(report));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ExportAsync_DateOnlyRoundedBeyondTheLastDay_IsOutOfRange(
        TabularType type
    )
    {
        // Act
        var report = await Export.ExportAsync(
            [new Value<DateOnly>(1, DateOnly.MaxValue)],
            Map<DateOnly>(c => c.Rounding(TimeSpan.FromDays(7))),
            new MemoryStream(),
            type,
            new TabularExportOptions(),
            Token);

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.OutOfRange, report.FatalError?.Code);
    }

    [Fact]
    public async Task ExportAsync_DateTimeBefore1900IntoExcel_IsOutOfRange()
    {
        // Act
        var report = await ExcelInstance.ExportAsync(
            [new Value<DateTime>(1, new DateTime(1899, 12, 31))],
            Map<DateTime>(),
            new MemoryStream(),
            Token);

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.OutOfRange, report.FatalError?.Code);
    }

    [Fact]
    public async Task ExportAsync_DateTimeOn1900IntoExcel_IsANativeDate()
    {
        // Act
        var (_, file) = await ExcelInstance.ExportAsync(
            [new Value<DateTime>(1, new DateTime(1900, 1, 1))],
            Map<DateTime>(),
            Token);

        // Assert
        Assert.Equal(["1", "1"], Cells(TabularType.Excel, file!)[0]);
    }

    [Fact]
    public async Task ExportAsync_UtcDateTimeWithFractionalSecondsIntoAUtcExcelColumn_ReadsBackExactly()
    {
        // Arrange
        var map = Map<DateTime>(c => c.ExcelAsUtc());
        var value = new DateTime(
            2024,
            4,
            1,
            8,
            30,
            15,
            250,
            DateTimeKind.Utc);

        // Act
        // WHY: The round trip of the own output is the checked contract, so export and reimport form one action.
        var (_, file) = await ExcelInstance.ExportAsync([new Value<DateTime>(1, value)], map, Token);
        var report = await ExcelInstance.ImportAsync(file!, map, Token);

        // Assert
        Assert.Equal(value, ValueOf(report));
        Assert.Equal(
            DateTimeKind.Utc,
            ValueOf(report)
                .Kind);
    }

    [Theory]
    [InlineData("90")]
    [InlineData("1.5")]
    public async Task ImportAsync_DurationWithoutAColon_IsRejectedAsHavingNoUnit(
        string text
    )
    {
        // Act
        var report = await ReadAsync<TimeSpan>(text, null, null, null);

        // Assert
        Assert.Equal(
            TabularErrorCodes.Conversion.InvalidFormat,
            Assert.Single(report.Errors)
                .Code);
    }

    [Theory]
    [InlineData(ExcelDurationUnit.Minutes, 90d)]
    [InlineData(ExcelDurationUnit.Seconds, 5400d)]
    [InlineData(ExcelDurationUnit.Milliseconds, 5400000d)]
    public async Task ExportAsync_DurationInExcel_IsWrittenInTheSmallerUnits(
        ExcelDurationUnit unit,
        double expected
    )
    {
        // Act
        var (_, file) = await ExcelInstance.ExportAsync(
            [new Value<TimeSpan>(1, TimeSpan.FromMinutes(90))],
            Map<TimeSpan>(c => c.ExcelDuration(unit)),
            Token);

        // Assert
        Assert.Equal(expected, double.Parse(Cells(TabularType.Excel, file!)[0][1]!, CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData(ExcelDurationUnit.Minutes)]
    [InlineData(ExcelDurationUnit.Seconds)]
    [InlineData(ExcelDurationUnit.Milliseconds)]
    public async Task ImportAsync_DurationInExcel_IsReadInTheSmallerUnits(
        ExcelDurationUnit unit
    )
    {
        // Arrange
        var map = Map<TimeSpan>(c => c.ExcelDuration(unit));

        // Act
        // WHY: The round trip of the own output is the checked contract, so export and reimport form one action.
        var (_, file) = await ExcelInstance.ExportAsync([new Value<TimeSpan>(1, TimeSpan.FromMinutes(90))], map, Token);
        var report = await ExcelInstance.ImportAsync(file!, map, Token);

        // Assert
        Assert.Equal(TimeSpan.FromMinutes(90), ValueOf(report));
    }

    [Theory]
    [InlineData("24:00")]
    [InlineData("23:60")]
    [InlineData("23:59:60")]
    public async Task ImportAsync_IsoTimeOutsideTheDay_IsAnInvalidFormat(
        string text
    )
    {
        // Act
        var report = await ReadAsync<TimeOnly>(text, null, null, null);

        // Assert
        Assert.Equal(
            TabularErrorCodes.Conversion.InvalidFormat,
            Assert.Single(report.Errors)
                .Code);
    }

    [Theory]
    [InlineData("2024-04-01T24:00:00")]
    [InlineData("2024-02-30T10:00:00")]
    [InlineData("2024-04-01X10:00:00")]
    [InlineData("2024-04-01T1:00")]
    public async Task ImportAsync_TimestampWithAnInvalidDateOrTime_IsAnInvalidFormat(
        string text
    )
    {
        // Act
        var report = await ReadAsync<DateTime>(text, null, null, null);

        // Assert
        Assert.Equal(
            TabularErrorCodes.Conversion.InvalidFormat,
            Assert.Single(report.Errors)
                .Code);
    }

    [Fact]
    public async Task ExportAsync_ZonelessDateTimeInADaylightGapOfTheFileZone_FailsTheExport()
    {
        // Act
        var (report, _) = await ExportTextAsync(
            new DateTime(2024, 3, 31, 2, 30, 0),
            Map<DateTime>(c => c.FileTimeZone(s_berlin)));

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Equal(TabularErrorCodes.Conversion.InvalidFormat, report.FatalError?.Code);
    }

    [Fact]
    public async Task ExportAsync_ZonelessDateTimeIntoAUtcExcelColumn_ReadsBackAsUtc()
    {
        // Arrange
        var map = Map<DateTime>(c => c.ExcelAsUtc());

        // Act
        // WHY: The round trip of the own output is the checked contract, so export and reimport form one action.
        var (_, file) = await ExcelInstance.ExportAsync(
            [new Value<DateTime>(1, new DateTime(2024, 4, 1, 8, 30, 0))],
            map,
            Token);

        var report = await ExcelInstance.ImportAsync(file!, map, Token);

        // Assert
        Assert.Equal(
            new DateTime(
                2024,
                4,
                1,
                8,
                30,
                0,
                DateTimeKind.Utc),
            ValueOf(report));
    }

    [Theory]
    [InlineData(ExcelDurationUnit.Days)]
    [InlineData(ExcelDurationUnit.Hours)]
    public async Task ExportAsync_DurationThatTheExcelNumberCannotHoldExactly_IsAPrecisionLoss(
        ExcelDurationUnit unit
    )
    {
        // Act
        var report = await ExcelInstance.ExportAsync(
            [new Value<TimeSpan>(1, TimeSpan.FromDays(100000) + TimeSpan.FromTicks(1))],
            Map<TimeSpan>(c => c.ExcelDuration(unit)),
            new MemoryStream(),
            Token);

        // Assert
        Assert.Equal(TabularErrorCodes.Conversion.PrecisionLoss, report.FatalError?.Code);
    }

    [Theory]
    [InlineData("1:2:3:4:5")]
    [InlineData("1:xx")]
    public async Task ImportAsync_DurationWithColonsInNoKnownLayout_IsAnInvalidFormat(
        string text
    )
    {
        // Act
        var report = await ReadAsync<TimeSpan>(text, null, null, null);

        // Assert
        Assert.Equal(
            TabularErrorCodes.Conversion.InvalidFormat,
            Assert.Single(report.Errors)
                .Code);
    }

    /// <summary>A fixed culture with 12-hour patterns that ISO time text does not match.</summary>
    private static CultureInfo TwelveHourCulture()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.ShortTimePattern = "h.mm tt";
        culture.DateTimeFormat.LongTimePattern = "h.mm.ss tt";
        culture.DateTimeFormat.AMDesignator = "vorm.";
        culture.DateTimeFormat.PMDesignator = "nachm.";

        return culture;
    }
}
