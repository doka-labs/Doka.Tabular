using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>Zone IDs with surrounding spaces follow the trim rule of the zone column.</summary>
public sealed partial class TimeZoneColumnTests
{
    [Fact]
    public async Task ImportAsync_ZoneWithSurroundingSpacesInATrimmedZoneColumn_ResolvesTheZone()
    {
        // Arrange
        var map = TrimmedZoneMap(trim: true);

        // Act
        var report = await CsvInstance.ImportAsync(CsvText(Row(1, "2024-07-01T12:00:00", $"  {Berlin} ")), map, Token);

        // Assert
        AssertSucceeded(report);
        Assert.Equal(
            Instant(7, 1, 12, 0, 2),
            Assert.Single(report.Items!)
                .At);
    }

    [Fact]
    public async Task ImportAsync_ZoneWithSurroundingSpacesInAnUntrimmedZoneColumn_IsAnUnknownTimeZone()
    {
        // Arrange
        var map = TrimmedZoneMap(trim: false);

        // Act
        var report = await CsvInstance.ImportAsync(CsvText(Row(1, "2024-07-01T12:00:00", $"  {Berlin} ")), map, Token);

        // Assert
        Assert.Equal(
            TabularErrorCodes.Conversion.UnknownTimeZone,
            Assert.Single(report.Errors)
                .Code);
    }

    private static TabularMap<Stamp<DateTimeOffset>> TrimmedZoneMap(
        bool trim
    ) => TabularMap
        .For<Stamp<DateTimeOffset>>()
        .Column(x => x.Key, index: 0)
        .Column(x => x.Zone, index: 1, configure: c => c.Trim(trim))
        .Column(x => x.At, index: 2, configure: c => c.FileTimeZoneFrom(s_zone))
        .Build();
}
