using System.Data.Common;
using System.Linq;
using Doka.Tabular.Csv;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace Doka.Tabular.EntityFrameworkCore.Tests;

/// <summary>
/// Within the rows of a table: a cancellation between groups stops before the next row, values shared with later
/// targets are read after the entity is saved, and save errors are assigned to the target that wrote the entity.
/// </summary>
public sealed class RowWriteTests
{
    private static readonly CsvFormat s_csv = new(new CsvFormatOptions());

    private static readonly CsvImportOptions s_partial = new() { Strategy = ImportStrategy.Partial };

    private static readonly TabularMap<AddressDto> s_addresses = TabularMap
        .For<AddressDto>()
        .Column(
            x => x.PersonnelNumber,
            index: 0,
            key: ColumnKey.Create("addressNumber"),
            configure: c => c.ImportOnly())
        .Column(x => x.City, index: 3)
        .Build();

    private static readonly TabularErrorCode s_userRejected = TabularErrorCode.Create("user.rejected");

    private static readonly TabularErrorCode s_addressRejected = TabularErrorCode.Create("address.rejected");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ImportAsync_CancellationWhileTheNextGroupTransactionStarts_IsCanceledAfterTheCommittedGroup()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        await using var context = new TabularTestContext(
            Options(sqlite, new StopSecondTransaction(cancellation, cancel: true)));

        var target = TestMaps
            .Upsert(TabularDatabase.ForContext(context))
            .WithOptions(new TabularWriteOptions { CommitGroupSize = 1 });

        // Act
        var report = await s_csv.ImportAsync(
            TestMaps.Csv([.. TestMaps.Rows(3)]),
            TestMaps.Users,
            target,
            s_partial,
            cancellation.Token);

        // Assert
        Assert.Equal((ReportStatus.Canceled, 1L, null), (report.Status, report.RowsImported, report.FatalError));
        Assert.Equal([1], await NumbersAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_CanceledExceptionWithoutCancellationOfTheCall_FailsAfterTheCommittedGroup()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        await using var context = new TabularTestContext(
            Options(sqlite, new StopSecondTransaction(cancellation, cancel: false)));

        var target = TestMaps
            .Upsert(TabularDatabase.ForContext(context))
            .WithOptions(new TabularWriteOptions { CommitGroupSize = 1 });

        // Act
        var report = await s_csv.ImportAsync(
            TestMaps.Csv([.. TestMaps.Rows(3)]),
            TestMaps.Users,
            target,
            s_partial,
            cancellation.Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, 1L, TabularErrorCodes.Persistence.OperationFailed),
            (report.Status, report.RowsImported, report.FatalError?.Code));

        Assert.Equal([1], await NumbersAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_CancellationDuringAGroupCommit_StopsBeforeTheNextRow()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        await using var context = new TabularTestContext(Options(sqlite, new CancelOnCommit(cancellation)));
        var target = TestMaps
            .Upsert(TabularDatabase.ForContext(context))
            .WithOptions(new TabularWriteOptions { CommitGroupSize = 1 });

        // Act
        var report = await s_csv.ImportAsync(
            TestMaps.Csv([.. TestMaps.Rows(3)]),
            TestMaps.Users,
            target,
            s_partial,
            cancellation.Token);

        // Assert
        Assert.Equal((ReportStatus.Canceled, 1L), (report.Status, report.RowsImported));
        Assert.Equal([1], await NumbersAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_DatabaseRejectsAnEntityWhoseValueALaterTargetUses_IsARowErrorOfThatRow()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using (var setup = new TabularTestContext(Options(sqlite)))
        {
            setup.Users.Add(User.Create(9, "taken@example.org", "Taken"));
            await setup.SaveChangesAsync(Token);
        }

        await using var context = new TabularTestContext(Options(sqlite));
        var (map, destination) = UserWithAddress(TabularDatabase.ForContext(context));

        // Act
        var report = await s_csv.ImportAsync(
            TestMaps.Csv("1,taken@example.org,A,Berlin", "2,b@example.org,B,Bonn"),
            map,
            destination,
            s_partial,
            Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal((TestMaps.DuplicateEmail, 1L), (error.Code, error.Location.RecordNumber));
        Assert.Equal([2, 9], await NumbersAsync(sqlite));
        Assert.Equal(["Bonn"], await CitiesAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_ReadingASharedValueThrows_FailsWithACallbackErrorAndWritesNothing()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(Options(sqlite));
        var rows = RowMap.Create();
        var userRole = rows.Add(TestMaps.Users);
        var map = rows.Build();
        var users = TestMaps.Upsert(TabularDatabase.ForContext(context));
        users.Value(userRole, user => Unreadable(user));
        var destination = TabularDestination
            .For(map)
            .Bind(userRole, users)
            .Build();

        // Act
        var report = await s_csv.ImportAsync(TestMaps.Csv([.. TestMaps.Rows(2)]), map, destination, s_partial, Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Callback.Failed),
            (report.Status, report.FatalError?.Code));

        Assert.Contains("Reading a value", report.FatalError?.Message, StringComparison.Ordinal);
        Assert.Empty(await NumbersAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_DatabaseErrorThatNamesNoEntity_BelongsToTheLastTarget()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(Options(sqlite, new RejectCity("BAD", nameTheAddress: false)));
        var (map, destination) = UserWithAddress(
            TabularDatabase.ForContext(context),
            userErrors: errors => errors.Database(_ => s_userRejected),
            addressErrors: errors => errors.Database(_ => s_addressRejected));

        // Act
        var report = await s_csv.ImportAsync(
            TestMaps.Csv("1,a@example.org,A,BAD", "2,b@example.org,B,Bonn"),
            map,
            destination,
            s_partial,
            Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal((s_addressRejected, 1L), (error.Code, error.Location.RecordNumber));
        Assert.Equal([2], await NumbersAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_DatabaseErrorAssignmentThrows_FailsWithACallbackErrorAndWritesNothing()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(Options(sqlite, new RejectCity("BAD", nameTheAddress: true)));
        var (map, destination) = UserWithAddress(
            TabularDatabase.ForContext(context),
            addressErrors: errors => errors.Database(_ => throw new InvalidOperationException("No code.")));

        // Act
        var report = await s_csv.ImportAsync(
            TestMaps.Csv("1,a@example.org,A,BAD", "2,b@example.org,B,Bonn"),
            map,
            destination,
            s_partial,
            Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Callback.Failed),
            (report.Status, report.FatalError?.Code));

        Assert.Contains("database error assignment", report.FatalError?.Message, StringComparison.Ordinal);
        Assert.Empty(await NumbersAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_DatabaseErrorThatNamesTheEntity_BelongsToTheTargetThatWroteIt()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(Options(sqlite, new RejectCity("BAD", nameTheAddress: true)));
        var (map, destination) = UserWithAddress(
            TabularDatabase.ForContext(context),
            userErrors: errors => errors.Database(_ => s_userRejected),
            addressErrors: errors => errors.Database(_ => s_addressRejected));

        // Act
        var report = await s_csv.ImportAsync(
            TestMaps.Csv("1,a@example.org,A,BAD", "2,b@example.org,B,Bonn"),
            map,
            destination,
            s_partial,
            Token);

        // Assert
        Assert.Equal(
            s_addressRejected,
            Assert.Single(report.Errors)
                .Code);

        Assert.Equal([2], await NumbersAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_CreateReadsAValueOfATargetBoundAfterIt_GetThrowsForTheValue()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(Options(sqlite));
        var database = TabularDatabase.ForContext(context);
        var rows = RowMap.Create();
        var userRole = rows.Add(TestMaps.Users);
        var addressRole = rows.Add(s_addresses);
        var map = rows.Build();
        var addresses = database.PrepareInsert<AddressDto, Address>(
            set: data => data.Addresses,
            create: dto => Address.Create(dto.PersonnelNumber, dto.City));

        var addressId = addresses.Value(addressRole, address => address.Id);
        Exception? thrown = null;
        var users = database.PrepareInsert<UserDto, User>(
            set: data => data.Users,
            create: (dto, values) =>
            {
                thrown = Record.Exception(() => values.Get(addressId));

                return User.Create(dto.PersonnelNumber, dto.Email, dto.Name);
            });

        var destination = TabularDestination
            .For(map)
            .Bind(userRole, users)
            .Bind(addressRole, addresses)
            .Build();

        // Act
        await s_csv.ImportAsync(TestMaps.Csv("1,a@example.org,A,Berlin"), map, destination, s_partial, Token);

        // Assert
        Assert.Equal(
            "value",
            Assert.IsType<ArgumentException>(thrown)
                .ParamName);
    }

    private static long Unreadable(
        User user
    ) => throw new InvalidOperationException($"The value of user {user.PersonnelNumber} cannot be read.");

    private static (RowMap Map, TabularRowDestination Destination) UserWithAddress(
        TabularDatabase<TabularTestContext> database,
        Action<TabularWriteErrors>? userErrors = null,
        Action<TabularWriteErrors>? addressErrors = null
    )
    {
        var rows = RowMap.Create();
        var userRole = rows.Add(TestMaps.Users);
        var addressRole = rows.Add(s_addresses);
        var map = rows.Build();
        var users = userErrors is null
            ? TestMaps.Upsert(database)
            : database.PrepareUpsert<UserDto, User>(
                set: data => data.Users,
                match: TestMaps.UserMatch,
                create: dto => User.Create(dto.PersonnelNumber, dto.Email, dto.Name),
                update: (user, dto) => user.SetEmail(dto.Email),
                errors: userErrors);

        var userId = users.Value(userRole, user => user.Id);
        var addresses = database.PrepareInsert<AddressDto, Address>(
            set: data => data.Addresses,
            create: (dto, values) => Address.Create(values.Get(userId), dto.City),
            errors: addressErrors);

        return (map, TabularDestination
            .For(map)
            .Bind(userRole, users)
            .Bind(addressRole, addresses)
            .Build());
    }

    private static async Task<SqliteFile> OpenAsync()
    {
        var sqlite = await SqliteFile.OpenAsync(Token);
        await using var context = new TabularTestContext(Options(sqlite));
        await context.Database.EnsureCreatedAsync(Token);

        return sqlite;
    }

    private static DbContextOptions<TabularTestContext> Options(
        SqliteFile sqlite,
        params IInterceptor[] interceptors
    ) => new DbContextOptionsBuilder<TabularTestContext>()
        .UseSqlite(sqlite.Connection)
        .AddInterceptors(interceptors)
        .Options;

    private static async Task<List<int>> NumbersAsync(
        SqliteFile sqlite
    )
    {
        await using var context = new TabularTestContext(Options(sqlite));

        return await context
            .Users
            .OrderBy(user => user.PersonnelNumber)
            .Select(user => user.PersonnelNumber)
            .ToListAsync(Token);
    }

    private static async Task<List<string>> CitiesAsync(
        SqliteFile sqlite
    )
    {
        await using var context = new TabularTestContext(Options(sqlite));

        return await context
            .Addresses
            .OrderBy(address => address.City)
            .Select(address => address.City)
            .ToListAsync(Token);
    }

    /// <summary>
    /// Stops the start of the second transaction with a canceled exception, after canceling the call or without it,
    /// as a provider does that observes the token of the call.
    /// </summary>
    private sealed class StopSecondTransaction : DbTransactionInterceptor
    {
        private readonly bool _cancel;
        private readonly CancellationTokenSource _cancellation;
        private int _starts;

        public StopSecondTransaction(
            CancellationTokenSource cancellation,
            bool cancel
        )
        {
            _cancellation = cancellation;
            _cancel = cancel;
        }

        public override ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(
            DbConnection connection,
            TransactionStartingEventData eventData,
            InterceptionResult<DbTransaction> result,
            CancellationToken cancellationToken = default
        )
        {
            if (++_starts < 2)
            {
                return ValueTask.FromResult(result);
            }

            if (!_cancel)
            {
                throw new OperationCanceledException("The start was stopped.");
            }

            _cancellation.Cancel();

            throw new OperationCanceledException(_cancellation.Token);
        }
    }

    /// <summary>Cancels the call once the first transaction is committed.</summary>
    private sealed class CancelOnCommit : DbTransactionInterceptor
    {
        private readonly CancellationTokenSource _cancellation;

        public CancelOnCommit(
            CancellationTokenSource cancellation
        )
        {
            _cancellation = cancellation;
        }

        public override Task TransactionCommittedAsync(
            DbTransaction transaction,
            TransactionEndEventData eventData,
            CancellationToken cancellationToken = default
        )
        {
            _cancellation.Cancel();

            return Task.CompletedTask;
        }
    }

    /// <summary>Rejects the save of an added address with the given city, naming that address or no entity at all.</summary>
    private sealed class RejectCity : SaveChangesInterceptor
    {
        private readonly string _city;
        private readonly bool _nameTheAddress;

        public RejectCity(
            string city,
            bool nameTheAddress
        )
        {
            _city = city;
            _nameTheAddress = nameTheAddress;
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            var rejected = Assert
                .IsType<TabularTestContext>(eventData.Context)
                .ChangeTracker
                .Entries<Address>()
                .Where(entry => entry.State == EntityState.Added && entry.Entity.City == _city)
                .ToList();

            if (rejected.Count == 0)
            {
                return ValueTask.FromResult(result);
            }

            throw _nameTheAddress
                ? new DbUpdateException("The address was rejected.", [.. rejected])
                : new DbUpdateException("The batch was rejected.");
        }
    }
}
