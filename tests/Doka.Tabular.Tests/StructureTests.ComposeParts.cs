using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>Composed values of three and four parts.</summary>
public sealed partial class StructureTests
{
    private static readonly Dated[] s_midApril = [new(1, new DateOnly(2024, 4, 15))];

    private static readonly Released[] s_release = [new(1, new Version(1, 2, 3, 4))];

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_ComposeOfThreeParts_PassesEachPartFromItsColumn(
        TabularType type
    )
    {
        // Act
        var report = await Import.ImportAsync(Create(type, [1, 15, 4, 2024]), type, DatedMap(), Token);

        // Assert
        Assert.Equal(
            new DateOnly(2024, 4, 15),
            Assert.Single(report.Items!)
                .Day);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ExportAsync_ComposeOfThreeParts_WritesEachPartIntoItsColumn(
        TabularType type
    )
    {
        // Act
        var (_, file) = await Export.ExportAsync(s_midApril, DatedMap(), type, Token);

        // Assert
        Assert.Equal(["1", "15", "4", "2024"], Cells(type, file!)[0]);
    }

    [Fact]
    public async Task ImportAsync_ComposeOfThreePartsWithAnInvalidPart_SkipsReadAndReportsThePart()
    {
        // Arrange
        var calls = 0;
        var map = DatedMap(() => calls++);

        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8("1,15,x,2024"), map, Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(ColumnKey.Create("month"), error.Location.ColumnKey);
        Assert.Equal(0, calls);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_ComposeOfFourParts_PassesEachPartFromItsColumn(
        TabularType type
    )
    {
        // Act
        var report = await Import.ImportAsync(Create(type, [1, 4, 3, 2, 1]), type, ReleasedMap(), Token);

        // Assert
        Assert.Equal(
            new Version(1, 2, 3, 4),
            Assert.Single(report.Items!)
                .Version);
    }

    [Theory]
    [MemberData(nameof(Types), MemberType = typeof(TestFiles))]
    public async Task ExportAsync_ComposeOfFourParts_WritesEachPartIntoItsColumn(
        TabularType type
    )
    {
        // Act
        var (_, file) = await Export.ExportAsync(s_release, ReleasedMap(), type, Token);

        // Assert
        Assert.Equal(["1", "4", "3", "2", "1"], Cells(type, file!)[0]);
    }

    [Fact]
    public async Task ImportAsync_ComposeOfFourPartsWithAnInvalidPart_SkipsReadAndReportsThePart()
    {
        // Arrange
        var calls = 0;
        var map = ReleasedMap(() => calls++);

        // Act
        var report = await CsvInstance.ImportAsync(TestInput.Utf8("1,x,3,2,1"), map, Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(ColumnKey.Create("build"), error.Location.ColumnKey);
        Assert.Equal(0, calls);
    }

    /// <summary>A date composed of year, month, and day; the columns hold day, month, and year.</summary>
    private static TabularMap<Dated> DatedMap(
        Action? onRead = null
    ) => TabularMap
        .For<Dated>()
        .Column(x => x.Key, index: 0)
        .Compose(
            x => x.Day,
            c => c.Field<int>(index: 3, key: ColumnKey.Create("year")),
            c => c.Field<int>(index: 2, key: ColumnKey.Create("month")),
            c => c.Field<int>(index: 1, key: ColumnKey.Create("day")),
            read: (year, month, day) =>
            {
                onRead?.Invoke();

                return new DateOnly(year, month, day);
            },
            write: date => (date.Year, date.Month, date.Day))
        .Build();

    /// <summary>A version composed of its four numbers; the columns hold them in reverse order.</summary>
    private static TabularMap<Released> ReleasedMap(
        Action? onRead = null
    ) => TabularMap
        .For<Released>()
        .Column(x => x.Key, index: 0)
        .Compose(
            x => x.Version,
            c => c.Field<int>(index: 4, key: ColumnKey.Create("major")),
            c => c.Field<int>(index: 3, key: ColumnKey.Create("minor")),
            c => c.Field<int>(index: 2, key: ColumnKey.Create("patch")),
            c => c.Field<int>(index: 1, key: ColumnKey.Create("build")),
            read: (major, minor, patch, build) =>
            {
                onRead?.Invoke();

                return new Version(major, minor, patch, build);
            },
            write: version => (version.Major, version.Minor, version.Build, version.Revision))
        .Build();

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public sealed record Dated(
        int Key,
        DateOnly Day
    );

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public sealed record Released(
        int Key,
        Version Version
    );
}
