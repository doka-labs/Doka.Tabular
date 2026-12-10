using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

public sealed partial class TimeZoneColumnTests
{
    /// <summary>The single configuration error of a map whose Build() is expected to fail.</summary>
    private static TabularError BuildError(
        Func<TabularMap<Stamp<DateTime>>> build
    ) => Assert.Single(
        Assert.Throws<TabularConfigurationException>(build)
            .Errors);

    [Fact]
    public void Build_ZoneKeyThatIsNoColumnOfTheMap_IsRejected()
    {
        // Act
        var error = BuildError(() => TabularMap
            .For<Stamp<DateTime>>()
            .Column(x => x.Key, index: 0)
            .Column(x => x.At, index: 1, configure: c => c.FileTimeZoneFrom(ColumnKey.Create("Region")))
            .Build());

        // Assert
        Assert.Equal((TabularErrorCodes.Configuration.Invalid, s_at), (error.Code, error.Location.ColumnKey));
        Assert.Contains("Region", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_ZoneColumnThatIsNoString_IsRejected()
    {
        // Act
        var error = BuildError(() => TabularMap
            .For<Stamp<DateTime>>()
            .Column(x => x.Key, index: 0)
            .Column(x => x.At, index: 1, configure: c => c.FileTimeZoneFrom(ColumnKey.Create("Key")))
            .Build());

        // Assert
        Assert.Equal((TabularErrorCodes.Configuration.Invalid, s_at), (error.Code, error.Location.ColumnKey));
        Assert.Contains("maps Int32", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_TimeColumnAsItsOwnZoneColumn_IsRejected()
    {
        // Act
        var error = BuildError(() => TabularMap
            .For<Stamp<DateTime>>()
            .Column(x => x.Zone, index: 0)
            .Column(x => x.At, index: 1, configure: c => c.FileTimeZoneFrom(s_at))
            .Build());

        // Assert
        Assert.Equal((TabularErrorCodes.Configuration.Invalid, s_at), (error.Code, error.Location.ColumnKey));
        Assert.Contains("from itself", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_ZoneColumnThatIsNotImportedWithTheTimeColumn_IsRejected()
    {
        // Act
        var error = BuildError(() => TabularMap
            .For<Stamp<DateTime>>()
            .Column(x => x.Zone, index: 0, configure: c => c.ExportOnly())
            .Column(x => x.At, index: 1, configure: c => c.FileTimeZoneFrom(s_zone))
            .Build());

        // Assert
        Assert.Equal((TabularErrorCodes.Configuration.Invalid, s_at), (error.Code, error.Location.ColumnKey));
        Assert.Contains("imported and exported", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_ZoneColumnOfAPartOfAComposedValue_IsRejected()
    {
        // Act
        var error = BuildError(() => TabularMap
            .For<Stamp<DateTime>>()
            .Column(x => x.Zone, index: 0)
            .Compose(
                x => x.At,
                c => c.Field<DateTime>(
                    index: 1,
                    key: ColumnKey.Create("Local"),
                    configure: part => part.FileTimeZoneFrom(s_zone)),
                c => c.Field<int>(index: 2, key: ColumnKey.Create("Extra")),
                read: (local, _) => local,
                write: at => (at, 0))
            .Build());

        // Assert
        Assert.Equal(
            (TabularErrorCodes.Configuration.Invalid, ColumnKey.Create("Local")),
            (error.Code, error.Location.ColumnKey));

        Assert.Contains("composed value", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_ZoneColumnOnTheCustomLevelOfAConvertedColumn_IsRejected()
    {
        // Act
        var error = BuildError(() => TabularMap
            .For<Stamp<DateTime>>()
            .Column(x => x.Zone, index: 0)
            .Column(
                x => x.At,
                index: 1,
                configure: c => c
                    .FileTimeZoneFrom(s_zone)
                    .Convert(read: value => value, write: value => value))
            .Build());

        // Assert
        Assert.Equal((TabularErrorCodes.Configuration.Invalid, s_at), (error.Code, error.Location.ColumnKey));
        Assert.Contains("FileTimeZoneFrom", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void FileTimeZoneFrom_NullKey_ThrowsArgumentNullException()
    {
        // Act
        var exception = Record.Exception(() => TabularMap
            .For<Stamp<DateTime>>()
            .Column(x => x.At, index: 0, configure: c => c.FileTimeZoneFrom(null!)));

        // Assert
        Assert.Equal(
            "zoneColumn",
            Assert.IsType<ArgumentNullException>(exception)
                .ParamName);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_ZoneColumnOnTheBaseTypeOfAConversion_ResolvesEachRow(
        TabularType type
    )
    {
        // Arrange
        var map = TabularMap
            .For<Stamp<DateTime>>()
            .Column(x => x.Key, index: 0)
            .Column(x => x.Zone, index: 1)
            .Column(
                x => x.At,
                index: 2,
                configure: c => c.Convert(
                    read: value => value.UtcDateTime,
                    write: value => new DateTimeOffset(value),
                    configure: baseType => baseType.FileTimeZoneFrom(s_zone)))
            .Build();

        var file = Create(type, Row(1, "2024-07-01T12:00:00", Berlin), Row(2, "2024-07-01T12:00:00", NewYork));

        // Act
        var report = await Import.ImportAsync(file, type, map, Token);

        // Assert
        AssertSucceeded(report);
        Assert.Equal([Utc(7, 1, 10), Utc(7, 1, 16)], report.Items!.Select(item => item.At));
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_ZoneColumnInsideANestedMapWithKeyPrefix_ResolvesEachRow(
        TabularType type
    )
    {
        // Arrange
        var moment = TabularMap
            .For<Moment>()
            .Column(x => x.At, index: 0, configure: c => c.FileTimeZoneFrom(s_zone))
            .Column(x => x.Zone, index: 1)
            .Build();

        var map = TabularMap
            .For<Holder>()
            .Column(x => x.Name, index: 0)
            .Nested(
                x => x.Stamp,
                moment,
                e => e
                    .StartIndex(1)
                    .KeyPrefix(ColumnKey.Create("start")))
            .Build();

        var file = Create(type, ["Ada", "2024-07-01T12:00:00", NewYork], ["Bob", "2024-07-01T12:00:00", Berlin]);

        // Act
        var report = await Import.ImportAsync(file, type, map, Token);

        // Assert
        AssertSucceeded(report);
        Assert.Equal(
            [
                new Holder("Ada", new Moment(Instant(7, 1, 12, 0, -4), NewYork)),
                new Holder("Bob", new Moment(Instant(7, 1, 12, 0, 2), Berlin)),
            ],
            report.Items);

        Assert.Equal(
            [(Instant(7, 1, 12, 0, -4), TimeSpan.FromHours(-4)), (Instant(7, 1, 12, 0, 2), TimeSpan.FromHours(2))],
            report.Items!.Select(item => (item.Stamp.At, item.Stamp.At.Offset)));
    }

    private sealed record Holder(
        string Name,
        Moment Stamp
    );

    private sealed record Moment(
        DateTimeOffset At,
        string? Zone
    );
}
