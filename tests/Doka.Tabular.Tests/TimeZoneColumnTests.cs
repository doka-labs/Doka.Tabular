using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>DateTime and DateTimeOffset columns that take the time zone of each row from a string column.</summary>
public sealed partial class TimeZoneColumnTests
{
    private const string Berlin = "Europe/Berlin";

    private const string NewYork = "America/New_York";

    private static readonly ColumnKey s_zone = ColumnKey.Create("Zone");

    private static readonly ColumnKey s_at = ColumnKey.Create("At");

    private static readonly TabularImportOptions s_partial = new() { Strategy = ImportStrategy.Partial };

    public static TheoryData<TabularType, string?> OffsetZones => new()
    {
        { TabularType.Csv, null },
        { TabularType.Csv, "Mars/Olympus" },
        { TabularType.Excel, null },
        { TabularType.Excel, "Mars/Olympus" },
    };

    /// <summary>
    /// The key at index 0 and the time column with its zone column; the zone is declared and written before the time,
    /// with <paramref name="zoneLast" /> after it.
    /// </summary>
    private static TabularMap<Stamp<T>> Map<T>(
        Action<TabularColumnBuilder<T>> time,
        bool zoneLast
    )
    {
        var builder = TabularMap
            .For<Stamp<T>>()
            .Column(x => x.Key, index: 0);

        return (zoneLast
            ? builder
                .Column(x => x.At, index: 1, configure: time)
                .Column(x => x.Zone, index: 2)
            : builder
                .Column(x => x.Zone, index: 1)
                .Column(x => x.At, index: 2, configure: time)).Build();
    }

    private static TabularMap<Stamp<DateTimeOffset>> OffsetMap(
        Action<TabularColumnBuilder<DateTimeOffset>>? configure = null,
        bool zoneLast = false
    ) => Map<DateTimeOffset>(
        column =>
        {
            column.FileTimeZoneFrom(s_zone);
            configure?.Invoke(column);
        },
        zoneLast);

    private static TabularMap<Stamp<DateTime>> TimeMap(
        Action<TabularColumnBuilder<DateTime>>? configure = null,
        bool zoneLast = false
    ) => Map<DateTime>(
        column =>
        {
            column.FileTimeZoneFrom(s_zone);
            configure?.Invoke(column);
        },
        zoneLast);

    /// <summary>The cells of one row in the column order of <see cref="Map{T}" />.</summary>
    private static object?[] Row(
        int key,
        object? at,
        string? zone,
        bool zoneLast = false
    ) => zoneLast
        ? [key, at, zone]
        : [key, zone, at];

    private static DateTimeOffset Instant(
        int month,
        int day,
        int hour,
        int minute,
        double offsetHours
    ) => new(
        2024,
        month,
        day,
        hour,
        minute,
        0,
        TimeSpan.FromHours(offsetHours));

    private static DateTime Utc(
        int month,
        int day,
        int hour
    ) => new(
        2024,
        month,
        day,
        hour,
        0,
        0,
        DateTimeKind.Utc);

    /// <summary>The values with their offsets, because equal instants compare equal whatever the offset.</summary>
    private static List<(DateTimeOffset Value, TimeSpan Offset)> Offsets(
        ImportReport<Stamp<DateTimeOffset>> report
    ) =>
    [
        .. report.Items!.Select(item => (item.At, item.At.Offset)),
    ];

    private static void AssertSucceeded<T>(
        ImportReport<T> report
    ) => Assert.True(
        report.Status == ReportStatus.Succeeded,
        string.Join(" | ", report.Errors.Select(error => $"{error.Code.Value}: {error.Message}")));

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_IanaZoneIds_ResolveEachRowInItsOwnZone(
        TabularType type
    )
    {
        // Arrange
        var file = Create(
            type,
            Row(1, "2024-07-01T12:00:00", Berlin),
            Row(2, "2024-07-01T12:00:00", NewYork),
            Row(3, "2024-01-15T12:00:00", Berlin));

        // Act
        var report = await Import.ImportAsync(file, type, OffsetMap(), Token);

        // Assert
        AssertSucceeded(report);
        Assert.Equal(
            [
                (Instant(7, 1, 12, 0, 2), TimeSpan.FromHours(2)), (Instant(7, 1, 12, 0, -4), TimeSpan.FromHours(-4)),
                (Instant(1, 15, 12, 0, 1), TimeSpan.FromHours(1)),
            ],
            Offsets(report));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_WindowsZoneIds_ResolveLikeTheirIanaIds(
        TabularType type
    )
    {
        // Arrange
        var file = Create(
            type,
            Row(1, "2024-07-01T12:00:00", "W. Europe Standard Time"),
            Row(2, "2024-07-01T12:00:00", "Eastern Standard Time"));

        // Act
        var report = await Import.ImportAsync(file, type, OffsetMap(), Token);

        // Assert
        AssertSucceeded(report);
        Assert.Equal(
            [(Instant(7, 1, 12, 0, 2), TimeSpan.FromHours(2)), (Instant(7, 1, 12, 0, -4), TimeSpan.FromHours(-4))],
            Offsets(report));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_ZoneColumnAfterTheTimeColumn_IsReadFirst(
        TabularType type
    )
    {
        // Arrange
        var file = Create(
            type,
            Row(1, "2024-07-01T12:00:00", Berlin, zoneLast: true),
            Row(2, "2024-07-01T12:00:00", NewYork, zoneLast: true));

        // Act
        var report = await Import.ImportAsync(file, type, TimeMap(zoneLast: true), Token);

        // Assert
        AssertSucceeded(report);
        Assert.Equal(
            [(Utc(7, 1, 10), DateTimeKind.Utc), (Utc(7, 1, 16), DateTimeKind.Utc)],
            report.Items!.Select(item => (item.At, item.At.Kind)));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_EmptyZoneWithFileTimeZone_UsesTheFileTimeZone(
        TabularType type
    )
    {
        // Arrange
        var map = OffsetMap(c => c.FileTimeZone(TimeZoneInfo.FindSystemTimeZoneById(NewYork)));
        var file = Create(type, Row(1, "2024-07-01T12:00:00", null), Row(2, "2024-07-01T12:00:00", Berlin));

        // Act
        var report = await Import.ImportAsync(file, type, map, Token);

        // Assert
        AssertSucceeded(report);
        Assert.Equal(
            [(Instant(7, 1, 12, 0, -4), TimeSpan.FromHours(-4)), (Instant(7, 1, 12, 0, 2), TimeSpan.FromHours(2))],
            Offsets(report));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_EmptyZoneWithoutFileTimeZone_IsAnInvalidFormatOfTheTimeColumn(
        TabularType type
    )
    {
        // Arrange
        var file = Create(type, Row(1, "2024-07-01T12:00:00", null), Row(2, "2024-07-01T12:00:00", Berlin));

        // Act
        var report = await Import.ImportAsync(file, type, OffsetMap(), s_partial, Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(
            (TabularErrorCodes.Conversion.InvalidFormat, s_at, 1L),
            (error.Code, error.Location.ColumnKey, error.Location.RecordNumber));

        Assert.Equal([2], report.Items!.Select(item => item.Key));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_UnknownZone_IsAnUnknownTimeZoneOfTheTimeColumnInEveryRow(
        TabularType type
    )
    {
        // Arrange
        var file = Create(
            type,
            Row(1, "2024-07-01T12:00:00", "Mars/Olympus"),
            Row(2, "2024-07-01T12:00:00", Berlin),
            Row(3, "2024-07-01T12:00:00", "Mars/Olympus"));

        // Act
        var report = await Import.ImportAsync(file, type, TimeMap(), s_partial, Token);

        // Assert
        Assert.Equal(
            [
                (TabularErrorCodes.Conversion.UnknownTimeZone, s_at, 1L),
                (TabularErrorCodes.Conversion.UnknownTimeZone, s_at, 3L),
            ],
            report.Errors.Select(error => (error.Code, error.Location.ColumnKey, error.Location.RecordNumber)));

        Assert.All(
            report.Errors,
            error => Assert.Equal(
                ("The time zone is not known on this system.", null),
                (error.Message, error.SourceValue)));

        Assert.Equal([Utc(7, 1, 10)], report.Items!.Select(item => item.At));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_UnknownZoneWithIncludeSourceValue_ReleasesTheZoneAsSourceValue(
        TabularType type
    )
    {
        // Arrange
        var map = TabularMap
            .For<Stamp<DateTime>>()
            .Column(x => x.Key, index: 0)
            .Column(x => x.Zone, index: 1, configure: c => c.IncludeSourceValue())
            .Column(
                x => x.At,
                index: 2,
                configure: c => c
                    .FileTimeZoneFrom(s_zone)
                    .IncludeSourceValue())
            .Build();

        var file = Create(type, Row(1, "2024-07-01T12:00:00", "Mars/Olympus"));

        // Act
        var report = await Import.ImportAsync(file, type, map, Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(
            (TabularErrorCodes.Conversion.UnknownTimeZone, s_at, "Mars/Olympus"),
            (error.Code, error.Location.ColumnKey, error.SourceValue));
    }

    [Theory]
    [MemberData(nameof(OffsetZones))]
    public async Task ImportAsync_DateTimeOffsetTextWithOffsetAndNoUsableZone_KeepsItsOffset(
        TabularType type,
        string? zone
    )
    {
        // Arrange
        var file = Create(type, Row(1, "2024-07-01T12:00:00+02:00", zone));

        // Act
        var report = await Import.ImportAsync(file, type, OffsetMap(), Token);

        // Assert
        AssertSucceeded(report);
        Assert.Equal([(Instant(7, 1, 12, 0, 2), TimeSpan.FromHours(2))], Offsets(report));
    }

    [Theory]
    [MemberData(nameof(OffsetZones))]
    public async Task ImportAsync_DateTimeTextWithOffsetAndNoUsableZone_IsReadAsUtc(
        TabularType type,
        string? zone
    )
    {
        // Arrange
        var file = Create(type, Row(1, "2024-07-01T12:00:00Z", zone), Row(2, "2024-07-01T12:00:00-04:00", zone));

        // Act
        var report = await Import.ImportAsync(file, type, TimeMap(), Token);

        // Assert
        AssertSucceeded(report);
        Assert.Equal(
            [(Utc(7, 1, 12), DateTimeKind.Utc), (Utc(7, 1, 16), DateTimeKind.Utc)],
            report.Items!.Select(item => (item.At, item.At.Kind)));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_FailingZoneColumn_ReportsOnlyTheErrorOfTheZoneColumn(
        TabularType type
    )
    {
        // Arrange
        var map = TabularMap
            .For<Stamp<DateTime>>()
            .Column(x => x.Key, index: 0)
            .Column(x => x.At, index: 1, configure: c => c.FileTimeZoneFrom(s_zone))
            .Column(x => x.Zone, index: 2, configure: c => c.Required())
            .Build();

        var file = Create(type, [1, "2024-07-01T12:00:00", ""]);

        // Act
        var report = await Import.ImportAsync(file, type, map, Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Conversion.MissingValue, s_zone),
            (report.Status, error.Code, error.Location.ColumnKey));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ImportAsync_DaylightSavingGapOfTheRowZone_FollowsShiftInvalidTime(
        bool shift
    )
    {
        // Arrange
        var map = OffsetMap(c =>
        {
            if (shift)
            {
                c.ShiftInvalidTime();
            }
        });

        // WHY: 02:30 on 31 March lies in the gap of Berlin but not of New York, whose gap was on 10 March.
        var file = CsvText(Row(1, "2024-03-31T02:30:00", Berlin), Row(2, "2024-03-31T02:30:00", NewYork));

        // Act
        var report = await Import.ImportAsync(file, TabularType.Csv, map, s_partial, Token);

        // Assert
        Assert.Equal(
            shift
                ? []
                : [(TabularErrorCodes.Conversion.InvalidFormat, s_at, 1L)],
            report.Errors.Select(error => (error.Code, error.Location.ColumnKey, error.Location.RecordNumber)));

        Assert.Equal(
            shift
                ?
                [
                    (Instant(3, 31, 3, 30, 2), TimeSpan.FromHours(2)),
                    (Instant(3, 31, 2, 30, -4), TimeSpan.FromHours(-4)),
                ]
                : [(Instant(3, 31, 2, 30, -4), TimeSpan.FromHours(-4))],
            Offsets(report));
    }

    [Theory]
    [InlineData(AmbiguousTimeResolution.Earlier, 2)]
    [InlineData(AmbiguousTimeResolution.Later, 1)]
    public async Task ImportAsync_DaylightSavingOverlapOfTheRowZone_TakesTheChosenOffset(
        AmbiguousTimeResolution resolution,
        int offsetHours
    )
    {
        // Arrange
        var map = OffsetMap(c => c.ResolveAmbiguousTime(resolution));
        var file = CsvText(Row(1, "2024-10-27T02:30:00", Berlin));

        // Act
        var report = await Import.ImportAsync(file, TabularType.Csv, map, Token);

        // Assert
        AssertSucceeded(report);
        Assert.Equal([(Instant(10, 27, 2, 30, offsetHours), TimeSpan.FromHours(offsetHours))], Offsets(report));
    }

    [Fact]
    public async Task ImportAsync_DaylightSavingOverlapWithoutResolution_IsAnInvalidFormat()
    {
        // Arrange
        var file = CsvText(Row(1, "2024-10-27T02:30:00", Berlin));

        // Act
        var report = await Import.ImportAsync(file, TabularType.Csv, OffsetMap(), Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal((TabularErrorCodes.Conversion.InvalidFormat, s_at), (error.Code, error.Location.ColumnKey));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_TextWithAnExplicitOffset_KeepsItsOffset(
        TabularType type
    )
    {
        // Arrange
        var file = Create(type, Row(1, "2024-07-01T12:00:00-04:00", Berlin));

        // Act
        var report = await Import.ImportAsync(file, type, OffsetMap(), Token);

        // Assert
        AssertSucceeded(report);
        Assert.Equal([(Instant(7, 1, 12, 0, -4), TimeSpan.FromHours(-4))], Offsets(report));
    }

    [Fact]
    public async Task ImportAsync_NativeExcelDateWithoutExcelAsUtc_IsReadInTheZoneOfTheRow()
    {
        // Arrange
        var file = Workbook(
            false,
            new HashSet<int> { 2 },
            ("Sheet1", [Row(1, 45474.5, Berlin), Row(2, 45474.5, NewYork)]));

        // Act
        var report = await Import.ImportAsync(file, TabularType.Excel, TimeMap(), Token);

        // Assert
        AssertSucceeded(report);
        Assert.Equal([Utc(7, 1, 10), Utc(7, 1, 16)], report.Items!.Select(item => item.At));
    }

    [Fact]
    public async Task ImportAsync_NativeExcelDateWithExcelAsUtc_IgnoresTheZoneOfTheRow()
    {
        // Arrange
        // WHY: An unknown zone proves that the native UTC cell does not look up the zone at all.
        var file = Workbook(false, new HashSet<int> { 2 }, ("Sheet1", [Row(1, 45474.5, "Mars/Olympus")]));

        // Act
        var report = await Import.ImportAsync(file, TabularType.Excel, TimeMap(c => c.ExcelAsUtc()), Token);

        // Assert
        AssertSucceeded(report);
        Assert.Equal([(Utc(7, 1, 12), DateTimeKind.Utc)], report.Items!.Select(item => (item.At, item.At.Kind)));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_EmptyTimeCell_NeedsNoZone(
        TabularType type
    )
    {
        // Arrange
        var file = Create(type, Row(1, null, null));
        var map = Map<DateTime?>(column => column.FileTimeZoneFrom(s_zone), zoneLast: false);

        // Act
        var report = await Import.ImportAsync(file, type, map, Token);

        // Assert
        AssertSucceeded(report);
        Assert.Null(
            Assert.Single(report.Items!)
                .At);
    }

    private sealed record Stamp<T>(
        int Key,
        T At,
        string? Zone
    );
}
