using Xunit;

namespace Doka.Tabular.EntityFrameworkCore.Tests;

/// <summary>A match pairs mapped record fields with distinct entity properties and needs at least one pair.</summary>
public sealed class TabularMatchBuilderTests
{
    private static readonly TabularMap<UserDto> s_numberOnly = TabularMap
        .For<UserDto>()
        .Column(x => x.PersonnelNumber, index: 0)
        .Build();

    [Fact]
    public void Build_NoPair_Throws()
    {
        // Arrange
        var builder = TabularMatch.For<UserDto, User>(TestMaps.Users);

        // Act
        var exception = Record.Exception(builder.Build);

        // Assert
        Assert.IsType<InvalidOperationException>(exception);
    }

    [Fact]
    public void Part_RecordFieldTheMapDoesNotRead_ThrowsForTheRecordField()
    {
        // Arrange
        var builder = TabularMatch.For<UserDto, User>(s_numberOnly);

        // Act
        var exception = Record.Exception(() => builder.Part(dto => dto.Email, user => user.Email));

        // Assert
        Assert.Equal(
            "dto",
            Assert.IsType<ArgumentException>(exception)
                .ParamName);
    }

    [Fact]
    public void Part_EntityPropertyPairedTwice_ThrowsForTheEntityProperty()
    {
        // Arrange
        var builder = TabularMatch
            .For<UserDto, User>(TestMaps.Users)
            .Part(dto => dto.Email, user => user.Email);

        // Act
        var exception = Record.Exception(() => builder.Part(dto => dto.Name, user => user.Email));

        // Assert
        Assert.Equal(
            "entity",
            Assert.IsType<ArgumentException>(exception)
                .ParamName);
    }

    [Fact]
    public void Part_DistinctEntityProperties_BuildsTheMatch()
    {
        // Arrange
        var builder = TabularMatch
            .For<UserDto, User>(TestMaps.Users)
            .Part(dto => dto.Email, user => user.Email);

        // Act
        var exception = Record.Exception(() => builder
            .Part(dto => dto.Name, user => user.Name)
            .Build());

        // Assert
        Assert.Null(exception);
    }
}
