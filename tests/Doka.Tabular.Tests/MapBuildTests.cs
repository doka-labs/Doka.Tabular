using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>Map structures that Build or the role and key accessors reject, and their accepted counterparts.</summary>
public sealed class MapBuildTests
{
    private static readonly TabularMap<Person> s_people = TabularMap
        .For<Person>()
        .Column(x => x.Name, index: 0)
        .Build();

    private static readonly TabularMap<Place> s_places = TabularMap
        .For<Place>()
        .Column(x => x.City, index: 1)
        .Build();

    [Fact]
    public void Build_TwoFieldsWithTheSameKey_IsAConfigurationErrorNamingBothProperties()
    {
        // Arrange
        var builder = TabularMap
            .For<Place>()
            .Column(x => x.City, index: 0, key: ColumnKey.Create("shared"))
            .Column(x => x.Zip, index: 1, key: ColumnKey.Create("shared"));

        // Act
        var exception = Record.Exception(builder.Build);

        // Assert
        var error = Assert.Single(
            Assert.IsType<TabularConfigurationException>(exception)
                .Errors);

        Assert.Equal(ColumnKey.Create("shared"), error.Location.ColumnKey);
        Assert.Contains("is used by City, Zip", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_OnePropertyMappedTwice_IsAConfigurationErrorAtTheProperty()
    {
        // Arrange
        var builder = TabularMap
            .For<Place>()
            .Column(x => x.City, index: 0, key: ColumnKey.Create("first"))
            .Column(x => x.City, index: 1, key: ColumnKey.Create("second"));

        // Act
        var exception = Record.Exception(builder.Build);

        // Assert
        var error = Assert.Single(
            Assert.IsType<TabularConfigurationException>(exception)
                .Errors);

        Assert.Equal("City", error.Location.PropertyPath?.Value);
        Assert.Contains("mapped more than once", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_RowMapWithoutRoles_IsAConfigurationError()
    {
        // Act
        var exception = Record.Exception(() => RowMap
            .Create()
            .Build());

        // Assert
        var error = Assert.Single(
            Assert.IsType<TabularConfigurationException>(exception)
                .Errors);

        Assert.Equal("A row map needs at least one role.", error.Message);
    }

    [Fact]
    public void Build_RowExportMapWithAnUnboundRole_NamesTheRole()
    {
        // Arrange
        var rows = RowMap.Create();
        var person = rows.Add(s_people);
        _ = rows.Add(s_places);
        var builder = rows
            .Build()
            .From<Visit>()
            .Bind(person, x => x.Person);

        // Act
        var exception = Record.Exception(builder.Build);

        // Assert
        var error = Assert.Single(
            Assert.IsType<TabularConfigurationException>(exception)
                .Errors);

        Assert.Equal("The role 2 (Place) is not bound.", error.Message);
    }

    [Fact]
    public async Task Build_RowExportMapWithEveryRoleBound_ExportsEachRoleFromItsProperty()
    {
        // Arrange
        var rows = RowMap.Create();
        var person = rows.Add(s_people);
        var place = rows.Add(s_places);
        var export = rows
            .Build()
            .From<Visit>()
            .Bind(person, x => x.Person)
            .Bind(place, x => x.Place)
            .Build();

        // Act
        var (_, file) = await CsvInstance.ExportAsync(
            [new Visit(new Person("Ada"), new Place("Bonn", "53111"))],
            export,
            Token);

        // Assert
        Assert.Equal("Ada,Bonn", TestInput.Utf8Text(file!));
    }

    [Fact]
    public async Task ExportAsync_ImportOnlyRoleWithAnExportOnlyField_WritesNoColumnOfTheRole()
    {
        // Arrange
        var places = TabularMap
            .For<Place>()
            .Column(x => x.City, index: 1)
            .Column(x => x.Zip, index: 2, configure: c => c.ExportOnly())
            .Build();

        var rows = RowMap.Create();
        var person = rows.Add(s_people);
        var place = rows.Add(places, e => e.ImportOnly());
        var export = rows
            .Build()
            .From<Visit>()
            .Bind(person, x => x.Person)
            .Bind(place, x => x.Place)
            .Build();

        // Act
        var (_, file) = await CsvInstance.ExportAsync(
            [new Visit(new Person("Ada"), new Place("Bonn", "53111"))],
            export,
            Token);

        // Assert
        Assert.Equal("Ada", TestInput.Utf8Text(file!));
    }

    [Fact]
    public async Task ExportAsync_ExportedRoleWithAnExportOnlyField_WritesTheField()
    {
        // Arrange
        var places = TabularMap
            .For<Place>()
            .Column(x => x.City, index: 1)
            .Column(x => x.Zip, index: 2, configure: c => c.ExportOnly())
            .Build();

        var rows = RowMap.Create();
        var person = rows.Add(s_people);
        var place = rows.Add(places);
        var export = rows
            .Build()
            .From<Visit>()
            .Bind(person, x => x.Person)
            .Bind(place, x => x.Place)
            .Build();

        // Act
        var (_, file) = await CsvInstance.ExportAsync(
            [new Visit(new Person("Ada"), new Place("Bonn", "53111"))],
            export,
            Token);

        // Assert
        Assert.Equal("Ada,Bonn,53111", TestInput.Utf8Text(file!));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Bind_RoleOfAnotherRowMap_ThrowsArgumentException(
        int ordinal
    )
    {
        // Arrange
        var other = RowMap.Create();
        TabularRole<Person>[] foreign = [other.Add(s_people), other.Add(s_people)];
        var rows = RowMap.Create();
        _ = rows.Add(s_people);
        var builder = rows
            .Build()
            .From<Visit>();

        // Act
        var exception = Record.Exception(() => builder.Bind(foreign[ordinal], x => x.Person));

        // Assert
        Assert.Equal(
            "role",
            Assert.IsType<ArgumentException>(exception)
                .ParamName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task Get_RoleOfAnotherRowMap_ThrowsArgumentException(
        int ordinal
    )
    {
        // Arrange
        var other = RowMap.Create();
        TabularRole<Person>[] foreign = [other.Add(s_people), other.Add(s_people)];
        var rows = RowMap.Create();
        _ = rows.Add(s_people);
        var report = await CsvInstance.ImportAsync(TestInput.Utf8("Ada"), rows.Build(), Token);
        var row = Assert.Single(report.Items!);

        // Act
        var exception = Record.Exception(() => row.Get(foreign[ordinal]));

        // Assert
        Assert.Equal(
            "role",
            Assert.IsType<ArgumentException>(exception)
                .ParamName);
    }

    [Fact]
    public void Key_UnmappedProperty_ThrowsArgumentException()
    {
        // Act
        var exception = Record.Exception(() => s_places.Key(x => x.Zip));

        // Assert
        var argument = Assert.IsType<ArgumentException>(exception);
        Assert.Equal("property", argument.ParamName);
        Assert.StartsWith("The property Zip is not mapped.", argument.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void PadLeft_FieldOfAnotherTextType_ThrowsArgumentException()
    {
        // Act
        var exception = Record.Exception(() => TabularMap
            .For<Labeled>()
            .Column(x => x.Label, index: 0, configure: c => c.PadLeft(5, '0')));

        // Assert
        Assert.Equal(
            "builder",
            Assert.IsType<ArgumentException>(exception)
                .ParamName);
    }

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public sealed record Person(string Name);

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public sealed record Place(
        string City,
        string Zip
    );

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public sealed record Visit(
        Person Person,
        Place Place
    );

    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public sealed record Labeled(Label Label);

    /// <summary>A text-like value that is no string; PadLeft must reject it.</summary>
    public readonly record struct Label(string Text) : IEquatable<string?>
    {
        public bool Equals(
            string? other
        ) => Text == other;
    }
}
