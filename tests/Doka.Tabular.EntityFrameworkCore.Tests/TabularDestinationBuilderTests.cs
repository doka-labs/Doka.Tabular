using Xunit;

namespace Doka.Tabular.EntityFrameworkCore.Tests;

/// <summary>
/// A row destination binds each role of its row map once, to targets of one database description without own
/// settings, in an order where every shared value is written before it is used.
/// </summary>
public sealed class TabularDestinationBuilderTests
{
    private static readonly TabularMap<AddressDto> s_addresses = TabularMap
        .For<AddressDto>()
        .Column(
            x => x.PersonnelNumber,
            index: 0,
            key: ColumnKey.Create("addressNumber"),
            configure: c => c.ImportOnly())
        .Column(x => x.City, index: 3)
        .Build();

    [Fact]
    public void Build_NoRoleBound_Throws()
    {
        // Arrange
        var (map, _, _) = UserAndAddress();
        var builder = TabularDestination.For(map);

        // Act
        var exception = Record.Exception(builder.Build);

        // Assert
        Assert.IsType<InvalidOperationException>(exception);
    }

    [Fact]
    public void Build_MatchUsesAValueOfATargetBoundAfterIt_Throws()
    {
        // Arrange
        var (map, userRole, addressRole) = UserAndAddress();
        var database = Database();
        var (users, addresses) = UsersWithAddresses(database, userRole);
        var builder = TabularDestination
            .For(map)
            .Bind(addressRole, addresses)
            .Bind(userRole, users);

        // Act
        var exception = Record.Exception(builder.Build);

        // Assert
        Assert.Contains(
            "not bound before",
            Assert.IsType<InvalidOperationException>(exception)
                .Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Build_MatchUsesAValueOfATargetBoundBeforeIt_BuildsTheDestination()
    {
        // Arrange
        var (map, userRole, addressRole) = UserAndAddress();
        var database = Database();
        var (users, addresses) = UsersWithAddresses(database, userRole);
        var builder = TabularDestination
            .For(map)
            .Bind(userRole, users)
            .Bind(addressRole, addresses);

        // Act
        var exception = Record.Exception(builder.Build);

        // Assert
        Assert.Null(exception);
    }

    [Fact]
    public void Bind_RoleOfAnotherRowMap_ThrowsForTheRole()
    {
        // Arrange
        var (map, _, _) = UserAndAddress();
        var (_, otherRole, _) = UserAndAddress();
        var builder = TabularDestination.For(map);

        // Act
        var exception = Record.Exception(() => builder.Bind(otherRole, TestMaps.Upsert(Database())));

        // Assert
        Assert.Equal(
            "role",
            Assert.IsType<ArgumentException>(exception)
                .ParamName);
    }

    [Fact]
    public void Bind_RoleBoundTwice_ThrowsForTheRole()
    {
        // Arrange
        var (map, userRole, _) = UserAndAddress();
        var database = Database();
        var builder = TabularDestination
            .For(map)
            .Bind(userRole, TestMaps.Upsert(database));

        // Act
        var exception = Record.Exception(() => builder.Bind(userRole, TestMaps.Upsert(database)));

        // Assert
        Assert.Contains(
            "already bound",
            Assert.IsType<ArgumentException>(exception)
                .Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Bind_TargetWithOwnWriteOptions_ThrowsForTheRole()
    {
        // Arrange
        var (map, userRole, _) = UserAndAddress();
        var target = TestMaps
            .Upsert(Database())
            .WithOptions(new TabularWriteOptions { CommitGroupSize = 1 });

        var builder = TabularDestination.For(map);

        // Act
        var exception = Record.Exception(() => builder.Bind(userRole, target));

        // Assert
        Assert.Contains(
            "row destination",
            Assert.IsType<ArgumentException>(exception)
                .Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Bind_TargetWithOwnImportLog_ThrowsForTheRole()
    {
        // Arrange
        var (map, userRole, _) = UserAndAddress();
        var factory = Factory();
        var target = TestMaps
            .Upsert(TabularDatabase.ForFactory(factory))
            .WithImportLog(
                TabularJournal.ForFactory(factory),
                new TabularImportLogOptions { Scope = JournalScope.Create("users") });

        var builder = TabularDestination.For(map);

        // Act
        var exception = Record.Exception(() => builder.Bind(userRole, target));

        // Assert
        Assert.Contains(
            "row destination",
            Assert.IsType<ArgumentException>(exception)
                .Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Bind_TargetsOfTwoDatabaseDescriptions_ThrowsForTheRole()
    {
        // Arrange
        var (map, userRole, addressRole) = UserAndAddress();
        var builder = TabularDestination
            .For(map)
            .Bind(userRole, TestMaps.Upsert(Database()));

        var addresses = Database()
            .PrepareInsert<AddressDto, Address>(
                set: context => context.Addresses,
                create: dto => Address.Create(dto.PersonnelNumber, dto.City));

        // Act
        var exception = Record.Exception(() => builder.Bind(addressRole, addresses));

        // Assert
        Assert.Contains(
            "same database description",
            Assert.IsType<ArgumentException>(exception)
                .Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Bind_TargetWithAValueForARoleOfAnotherRowMap_ThrowsForTheRole()
    {
        // Arrange
        var (map, userRole, _) = UserAndAddress();
        var (_, otherRole, _) = UserAndAddress();
        var users = TestMaps.Upsert(Database());
        users.Value(otherRole, user => user.Id);
        var builder = TabularDestination.For(map);

        // Act
        var exception = Record.Exception(() => builder.Bind(userRole, users));

        // Assert
        Assert.Contains(
            "another row map",
            Assert.IsType<ArgumentException>(exception)
                .Message,
            StringComparison.Ordinal);
    }

    private static (TabularWriteTarget<UserDto, User> Users, TabularWriteTarget<AddressDto, Address> Addresses)
        UsersWithAddresses(
            TabularDatabase<TabularTestContext> database,
            TabularRole<UserDto> userRole
        )
    {
        var users = TestMaps.Upsert(database);
        var userId = users.Value(userRole, user => user.Id);
        var addresses = database.PrepareUpsert<AddressDto, Address>(
            set: context => context.Addresses,
            match: TabularMatch
                .For<AddressDto, Address>(s_addresses)
                .Part(dto => dto.PersonnelNumber, address => address.UserId, valueFrom: userId)
                .UseUniqueKey()
                .Build(),
            create: (dto, values) => Address.Create(values.Get(userId), dto.City),
            update: (address, dto) => address.SetCity(dto.City));

        return (users, addresses);
    }

    private static (RowMap Map, TabularRole<UserDto> Users, TabularRole<AddressDto> Addresses) UserAndAddress()
    {
        var rows = RowMap.Create();
        var users = rows.Add(TestMaps.Users);
        var addresses = rows.Add(s_addresses);

        return (rows.Build(), users, addresses);
    }

    private static TabularDatabase<TabularTestContext> Database() => TabularDatabase.ForFactory(Factory());

    // WHY: Binding and building only describe the destination; the in-memory connection is never opened.
    private static OptionsContextFactory Factory() => new(
        new DbContextOptionsBuilder<TabularTestContext>().UseSqlite("DataSource=:memory:")
            .Options);
}
