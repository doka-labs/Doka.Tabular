using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

public sealed partial class TimeZoneColumnTests
{
    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ExportAsync_ZoneColumn_WritesTheLocalTimeInTheZoneOfEachRecord(
        TabularType type
    )
    {
        // Arrange
        Stamp<DateTimeOffset>[] rows =
            [new(1, Instant(7, 1, 10, 0, 0), Berlin), new(2, Instant(7, 1, 10, 0, 0), NewYork)];

        // Act
        var (report, file) = await Export.ExportAsync(rows, OffsetMap(), type, Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(
            [(Berlin, "2024-07-01T12:00:00"), (NewYork, "2024-07-01T06:00:00")],
            Cells(type, file!)
                .Select(row => (row[1], row[2])));
    }

    [Fact]
    public async Task ExportAsync_UtcDateTimeInCsv_WritesTheLocalTimeWithoutAnOffset()
    {
        // Arrange
        Stamp<DateTime>[] rows = [new(1, Utc(1, 15, 12), Berlin), new(2, Utc(1, 15, 12), "Eastern Standard Time")];

        // Act
        var (report, file) = await Export.ExportAsync(rows, TimeMap(), TabularType.Csv, Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(
            ["2024-01-15T13:00:00", "2024-01-15T07:00:00"],
            Cells(TabularType.Csv, file!)
                .Select(row => row[2]));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ExportAsync_DateTimeOffsetsThenImport_RoundTripWithTheirOffsets(
        TabularType type
    )
    {
        // Arrange
        Stamp<DateTimeOffset>[] rows =
        [
            new(1, Instant(7, 1, 12, 30, 2), Berlin), new(2, Instant(1, 15, 8, 0, -5), NewYork),
            new(3, Instant(10, 27, 2, 30, 1), "W. Europe Standard Time"),
        ];

        var map = OffsetMap(c => c.ResolveAmbiguousTime(AmbiguousTimeResolution.Later), zoneLast: true);

        // Act
        // WHY: The round trip of the own output is the checked contract, so export and reimport form one action.
        var (_, file) = await Export.ExportAsync(rows, map, type, Token);
        var report = await Import.ImportAsync(file!, type, map, Token);

        // Assert
        AssertSucceeded(report);
        Assert.Equal(rows, report.Items);
        Assert.Equal(rows.Select(row => (row.At, row.At.Offset)), Offsets(report));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ExportAsync_UtcDateTimesThenImport_RoundTripAsUtc(
        TabularType type
    )
    {
        // Arrange
        Stamp<DateTime>[] rows =
        [
            new(1, Utc(7, 1, 10), Berlin), new(2, Utc(1, 15, 13), NewYork), new(3, Utc(3, 31, 1), Berlin),
        ];

        var map = TimeMap();

        // Act
        // WHY: The round trip of the own output is the checked contract, so export and reimport form one action.
        var (_, file) = await Export.ExportAsync(rows, map, type, Token);
        var report = await Import.ImportAsync(file!, type, map, Token);

        // Assert
        AssertSucceeded(report);
        Assert.Equal(rows, report.Items);
        Assert.All(report.Items!, item => Assert.Equal(DateTimeKind.Utc, item.At.Kind));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ExportAsync_EmptyZoneWithFileTimeZone_WritesTheLocalTimeOfTheFileTimeZone(
        TabularType type
    )
    {
        // Arrange
        var map = OffsetMap(c => c.FileTimeZone(TimeZoneInfo.FindSystemTimeZoneById(Berlin)));
        Stamp<DateTimeOffset>[] rows =
            [new(1, Instant(7, 1, 10, 0, 0), null), new(2, Instant(7, 1, 10, 0, 0), NewYork)];

        // Act
        var (report, file) = await Export.ExportAsync(rows, map, type, Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(
            ["2024-07-01T12:00:00", "2024-07-01T06:00:00"],
            Cells(type, file!)
                .Select(row => row[2]));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ExportAsync_EmptyZoneWithoutFileTimeZone_FailsWithAnInvalidFormatOfTheTimeColumn(
        TabularType type
    )
    {
        // Arrange
        Stamp<DateTimeOffset>[] rows = [new(1, Instant(7, 1, 10, 0, 0), Berlin), new(2, Instant(7, 1, 10, 0, 0), "")];

        // Act
        var (report, _) = await Export.ExportAsync(rows, OffsetMap(), type, Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Conversion.InvalidFormat, TabularErrorKind.Data, s_at, 2L),
            (report.Status, error.Code, error.Kind, error.Location.ColumnKey, error.Location.RecordNumber));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ExportAsync_UnknownZone_FailsWithAnUnknownTimeZoneOfTheTimeColumn(
        TabularType type
    )
    {
        // Arrange
        Stamp<DateTime>[] rows = [new(1, Utc(7, 1, 10), "Mars/Olympus")];

        // Act
        var (report, _) = await Export.ExportAsync(rows, TimeMap(), type, Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Conversion.UnknownTimeZone, TabularErrorKind.Data, s_at),
            (report.Status, error.Code, error.Kind, error.Location.ColumnKey));

        Assert.Equal("The time zone is not known on this system.", error.Message);
    }

    [Fact]
    public async Task ExportAsync_ExcelAsUtcNativeCell_IgnoresTheZoneOfTheRecord()
    {
        // Arrange
        // WHY: An unknown zone proves that the native UTC cell does not look up the zone at all.
        Stamp<DateTime>[] rows = [new(1, Utc(7, 1, 12), "Mars/Olympus")];

        // Act
        var (report, file) = await Export.ExportAsync(rows, TimeMap(c => c.ExcelAsUtc()), TabularType.Excel, Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal("45474.5", Cells(TabularType.Excel, file!)[0][2]);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ExportAsync_SelectionWithoutTheZoneColumn_IsAConfigurationError(
        TabularType type
    )
    {
        // Arrange
        Stamp<DateTime>[] rows = [new(1, Utc(7, 1, 12), Berlin)];
        var options = new TabularExportOptions { ColumnKeys = [ColumnKey.Create("Key"), s_at] };

        // Act
        var (report, _) = await Export.ExportAsync(rows, TimeMap(), type, options, Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Configuration.Invalid, s_at),
            (report.Status, error.Code, error.Location.ColumnKey));

        Assert.Contains("Zone", error.Message, StringComparison.Ordinal);
    }
}
