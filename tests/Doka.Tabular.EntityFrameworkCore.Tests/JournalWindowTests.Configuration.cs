using System.Linq;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace Doka.Tabular.EntityFrameworkCore.Tests;

/// <summary>
/// Import logs of lookups and row destinations, settings of the import log checked before the first read, and
/// failures and cancellations of the call while the journal starts.
/// </summary>
public sealed partial class JournalWindowTests
{
    private static readonly TabularImportLogOptions s_usersLog = new() { Scope = JournalScope.Create("users") };

    [Fact]
    public async Task ImportAsync_LookupWithImportLog_RecordsTheImportOnce()
    {
        // Arrange
        await using var database = await FileDatabase.CreateAsync();
        await database.SeedAsync(User.Create(1, "user1@example.org", "User 1"));
        var journal = TabularJournal.ForFactory(database.Plain);
        var lookup = Lookup(database)
            .WithImportLog(journal, s_usersLog);

        // Act
        var report = await s_csv.ImportAsync(TestMaps.Csv([.. TestMaps.Rows(1)]), TestMaps.Users, lookup, Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Succeeded, ImportJournalDecision.Processed),
            (report.Status, report.Journal?.Decision));

        Assert.Equal(1, await ImportLogCountAsync(database, journal));
    }

    [Fact]
    public async Task ImportAsync_LookupWithImportLogSameFileTwice_SkipsTheSecondImport()
    {
        // Arrange
        await using var database = await FileDatabase.CreateAsync();
        await database.SeedAsync(User.Create(1, "user1@example.org", "User 1"));
        var lookup = Lookup(database)
            .WithImportLog(TabularJournal.ForFactory(database.Plain), s_usersLog);

        await s_csv.ImportAsync(TestMaps.Csv([.. TestMaps.Rows(1)]), TestMaps.Users, lookup, Token);

        // Act
        var report = await s_csv.ImportAsync(TestMaps.Csv([.. TestMaps.Rows(1)]), TestMaps.Users, lookup, Token);

        // Assert
        Assert.Equal(ImportJournalDecision.Skipped, report.Journal?.Decision);
    }

    [Fact]
    public void WithImportLog_LookupWithoutJournal_ThrowsForTheJournal()
    {
        // Arrange
        var lookup = TabularDatabase
            .ForFactory(new OptionsContextFactory(new DbContextOptionsBuilder<TabularTestContext>().Options))
            .PrepareLookup(set: context => context.Users, match: TestMaps.UserMatch);

        // Act
        var exception = Record.Exception(() => lookup.WithImportLog(null!, s_usersLog));

        // Assert
        Assert.Equal(
            "journal",
            Assert.IsType<ArgumentNullException>(exception)
                .ParamName);
    }

    [Fact]
    public async Task ImportAsync_RowDestinationWithImportLog_RecordsTheImportAndWritesTheRows()
    {
        // Arrange
        await using var database = await FileDatabase.CreateAsync();
        var journal = TabularJournal.ForFactory(database.Plain);
        var (map, destination) = UsersOnly(database);

        // Act
        var report = await s_csv.ImportAsync(
            TestMaps.Csv([.. TestMaps.Rows(2)]),
            map,
            destination.WithImportLog(journal, s_usersLog),
            Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Succeeded, ImportJournalDecision.Processed),
            (report.Status, report.Journal?.Decision));

        await using var check = await database.PlainContextAsync();
        Assert.Equal((2, 1), (await check.Users.CountAsync(Token), await ImportLogCountAsync(database, journal)));
    }

    [Fact]
    public async Task ImportAsync_RowDestinationWithImportLogSameFileTwice_SkipsTheSecondImport()
    {
        // Arrange
        await using var database = await FileDatabase.CreateAsync();
        var (map, destination) = UsersOnly(database);
        var logged = destination.WithImportLog(TabularJournal.ForFactory(database.Plain), s_usersLog);
        await s_csv.ImportAsync(TestMaps.Csv([.. TestMaps.Rows(2)]), map, logged, Token);

        // Act
        var report = await s_csv.ImportAsync(TestMaps.Csv([.. TestMaps.Rows(2)]), map, logged, Token);

        // Assert
        Assert.Equal((ImportJournalDecision.Skipped, 0L), (report.Journal?.Decision, report.RowsImported));
    }

    [Fact]
    public void WithImportLog_RowDestinationWithoutOptions_ThrowsForTheOptions()
    {
        // Arrange
        var (_, destination) = UsersOnly(
            TabularDatabase.ForFactory(
                new OptionsContextFactory(new DbContextOptionsBuilder<TabularTestContext>().Options)));

        var journal = TabularJournal.ForFactory(
            new OptionsContextFactory(new DbContextOptionsBuilder<TabularTestContext>().Options));

        // Act
        var exception = Record.Exception(() => destination.WithImportLog(journal, null!));

        // Assert
        Assert.Equal(
            "options",
            Assert.IsType<ArgumentNullException>(exception)
                .ParamName);
    }

    [Fact]
    public async Task ImportAsync_ImportLogWithoutScope_FailsBeforeWriting()
    {
        // Arrange
        await using var database = await FileDatabase.CreateAsync();

        // Act
        var report = await ImportWithLogAsync(database, s_usersLog with { Scope = null! });

        // Assert
        await AssertNothingWrittenAsync(database, report, "scope");
    }

    [Fact]
    public async Task ImportAsync_ImportLogFileNameOf257Characters_FailsBeforeWriting()
    {
        // Arrange
        await using var database = await FileDatabase.CreateAsync();

        // Act
        var report = await ImportWithLogAsync(database, s_usersLog with { FileName = new string('f', 257) });

        // Assert
        await AssertNothingWrittenAsync(database, report, "file name");
    }

    [Fact]
    public async Task ImportAsync_ImportLogFileNameOf256Characters_IsRecorded()
    {
        // Arrange
        await using var database = await FileDatabase.CreateAsync();
        var fileName = new string('f', 256);

        // Act
        var report = await ImportWithLogAsync(database, s_usersLog with { FileName = fileName });

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        await using var check = await database.PlainContextAsync();
        Assert.Equal(
            fileName,
            (await TabularJournal
                .ForFactory(database.Plain)
                .QueryImports(check)
                .SingleAsync(Token)).FileName);
    }

    [Fact]
    public async Task ImportAsync_ImportLogWithUndefinedDuplicateBehavior_FailsBeforeWriting()
    {
        // Arrange
        await using var database = await FileDatabase.CreateAsync();

        // Act
        var report = await ImportWithLogAsync(
            database,
            s_usersLog with { DuplicateBehavior = (ImportDuplicateBehavior)9 });

        // Assert
        await AssertNothingWrittenAsync(database, report, "DuplicateBehavior");
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    [InlineData(4_294_967_295L)]
    public async Task ImportAsync_ImportLogCompletionTimeoutOutsideItsRange_FailsBeforeWriting(
        long milliseconds
    )
    {
        // Arrange
        await using var database = await FileDatabase.CreateAsync();

        // Act
        var report = await ImportWithLogAsync(
            database,
            s_usersLog with { CompletionTimeout = TimeSpan.FromMilliseconds(milliseconds) });

        // Assert
        await AssertNothingWrittenAsync(database, report, "CompletionTimeout");
    }

    [Theory]
    [InlineData(1L)]
    [InlineData(4_294_967_294L)]
    public async Task ImportAsync_ImportLogCompletionTimeoutAtTheEndsOfItsRange_Imports(
        long milliseconds
    )
    {
        // Arrange
        await using var database = await FileDatabase.CreateAsync();

        // Act
        var report = await ImportWithLogAsync(
            database,
            s_usersLog with { CompletionTimeout = TimeSpan.FromMilliseconds(milliseconds) });

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 2L), (report.Status, report.RowsImported));
    }

    [Theory]
    [InlineData(typeof(TabularImportLog))]
    [InlineData(typeof(TabularImportClaim))]
    public async Task ImportAsync_CancellationWhileTheJournalStarts_IsCanceledWithoutWriting(
        Type journalEntry
    )
    {
        // Arrange
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        await using var database = await FileDatabase.CreateAsync(new CancelOnJournalSave(cancellation, journalEntry));
        var destination = TestMaps
            .Upsert(TabularDatabase.ForFactory(database.Hooked))
            .WithImportLog(TabularJournal.ForFactory(database.Hooked), s_usersLog);

        // Act
        var report = await s_csv.ImportAsync(
            TestMaps.Csv([.. TestMaps.Rows(2)]),
            TestMaps.Users,
            destination,
            cancellation.Token);

        // Assert
        Assert.Equal((ReportStatus.Canceled, null, 0L), (report.Status, report.FatalError, report.RowsImported));
        await using var check = await database.PlainContextAsync();
        Assert.Equal(0, await check.Users.CountAsync(Token));
    }

    [Fact]
    public async Task ImportAsync_ClaimInsertFailsWithoutAnotherClaim_FailsTheJournalWithoutWriting()
    {
        // Arrange
        await using var database = await FileDatabase.CreateAsync(new RejectClaimInsert());
        var destination = TestMaps
            .Upsert(TabularDatabase.ForFactory(database.Hooked))
            .WithImportLog(TabularJournal.ForFactory(database.Hooked), s_usersLog);

        // Act
        var report = await s_csv.ImportAsync(TestMaps.Csv([.. TestMaps.Rows(2)]), TestMaps.Users, destination, Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Persistence.WriteFailed, 0L),
            (report.Status, report.FatalError?.Code, report.RowsImported));

        await using var check = await database.PlainContextAsync();
        Assert.Equal(0, await check.Users.CountAsync(Token));
    }

    private static TabularLookupTarget<UserDto, User> Lookup(
        FileDatabase database
    ) => TabularDatabase
        .ForFactory(database.Plain)
        .PrepareLookup(set: context => context.Users, match: TestMaps.UserMatch);

    private static (RowMap Map, TabularRowDestination Destination) UsersOnly(
        FileDatabase database
    ) => UsersOnly(TabularDatabase.ForFactory(database.Plain));

    private static (RowMap Map, TabularRowDestination Destination) UsersOnly(
        TabularDatabase<TabularTestContext> database
    )
    {
        var rows = RowMap.Create();
        var role = rows.Add(TestMaps.Users);
        var map = rows.Build();

        return (map, TabularDestination
            .For(map)
            .Bind(role, TestMaps.Upsert(database))
            .Build());
    }

    private static Task<ImportReport<UserDto>> ImportWithLogAsync(
        FileDatabase database,
        TabularImportLogOptions options
    ) => s_csv.ImportAsync(
        TestMaps.Csv([.. TestMaps.Rows(2)]),
        TestMaps.Users,
        TestMaps
            .Upsert(TabularDatabase.ForFactory(database.Plain))
            .WithImportLog(TabularJournal.ForFactory(database.Plain), options),
        Token);

    private static async Task AssertNothingWrittenAsync(
        FileDatabase database,
        ImportReport<UserDto> report,
        string topic
    )
    {
        Assert.Equal(ReportStatus.Failed, report.Status);
        var error = Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Configuration.Invalid, error.Code);
        Assert.Contains(topic, error.Message, StringComparison.Ordinal);
        await using var check = await database.PlainContextAsync();
        Assert.Equal(
            (0, 0),
            (await check.Users.CountAsync(Token), await TabularJournal
                .ForFactory(database.Plain)
                .QueryImports(check)
                .CountAsync(Token)));
    }

    private static async Task<int> ImportLogCountAsync(
        FileDatabase database,
        TabularJournal journal
    )
    {
        await using var check = await database.PlainContextAsync();

        return await journal
            .QueryImports(check)
            .CountAsync(Token);
    }

    /// <summary>Cancels the call when a journal entry of the given type is about to be added, as the token would.</summary>
    private sealed class CancelOnJournalSave : SaveChangesInterceptor
    {
        private readonly CancellationTokenSource _cancellation;
        private readonly Type _entry;

        public CancelOnJournalSave(
            CancellationTokenSource cancellation,
            Type entry
        )
        {
            _cancellation = cancellation;
            _entry = entry;
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            var adding = eventData.Context!
                .ChangeTracker
                .Entries()
                .Any(entry => entry.State == EntityState.Added && entry.Entity.GetType() == _entry);

            if (!adding)
            {
                return ValueTask.FromResult(result);
            }

            _cancellation.Cancel();

            throw new OperationCanceledException(_cancellation.Token);
        }
    }

    /// <summary>Rejects the insert of a claim with a database error that no other claim explains, like a full disk.</summary>
    private sealed class RejectClaimInsert : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            var claims = eventData.Context!
                .ChangeTracker
                .Entries<TabularImportClaim>()
                .Where(entry => entry.State == EntityState.Added)
                .ToList();

            return claims.Count == 0
                ? ValueTask.FromResult(result)
                : throw new DbUpdateException("The claim could not be stored.", [.. claims]);
        }
    }
}
