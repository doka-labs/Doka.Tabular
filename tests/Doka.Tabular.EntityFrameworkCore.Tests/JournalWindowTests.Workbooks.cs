using System.Linq;
using Doka.Tabular.Excel;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace Doka.Tabular.EntityFrameworkCore.Tests;

public sealed partial class JournalWindowTests
{
    [Fact]
    public async Task ImportAsync_WorkbookWithTwoImportLogs_IsAConfigurationErrorBeforeWriting()
    {
        // Arrange
        await using var database = await FileDatabase.CreateAsync();
        var journal = TabularJournal.ForFactory(database.Plain);
        var data = TabularDatabase.ForFactory(database.Plain);
        var options = new TabularImportLogOptions { Scope = s_scope };
        var sheets = ExcelImport.Create();
        sheets.Add(
            TabularSheetName.Create("First"),
            TestMaps.Users,
            Insert(data)
                .WithImportLog(journal, options));

        sheets.Add(
            TabularSheetName.Create("Second"),
            TestMaps.Users,
            Insert(data)
                .WithImportLog(journal, options));

        var file = await WorkbookAsync(
            [new UserDto(1, "a@example.org", "Ada")],
            [new UserDto(2, "b@example.org", "Bob")]);

        // Act
        var report = await new ExcelFormat(new ExcelFormatOptions()).ImportAsync(file, sheets.Build(), Token);

        // Assert
        await using var check = await database.PlainContextAsync();
        Assert.Equal(
            (ReportStatus.Failed,
                "One file has one import log; only one write target of a workbook may have an import log."),
            (report.Status, Assert.Single(report.Errors)
                .Message));

        Assert.Equal(
            (0, 0),
            (await check.Users.CountAsync(Token), await journal
                .QueryImports(check)
                .CountAsync(Token)));
    }

    [Fact]
    public async Task ImportAsync_WorkbookWithAFailingDuplicateGate_IsTheFatalErrorAndWritesNoSheet()
    {
        // Arrange
        await using var database = await FileDatabase.CreateAsync(new FailHashedImportLogSave());
        var data = TabularDatabase.ForFactory(database.Plain);
        var logged = Insert(data)
            .WithImportLog(TabularJournal.ForFactory(database.Hooked), new TabularImportLogOptions { Scope = s_scope });

        var sheets = ExcelImport.Create();
        var first = sheets.Add(TabularSheetName.Create("First"), TestMaps.Users, logged);
        var second = sheets.Add(TabularSheetName.Create("Second"), TestMaps.Users, Insert(data));
        var file = await WorkbookAsync(
            [new UserDto(1, "a@example.org", "Ada")],
            [new UserDto(2, "b@example.org", "Bob")]);

        // Act
        var report = await new ExcelFormat(new ExcelFormatOptions()).ImportAsync(file, sheets.Build(), Token);

        // Assert
        await using var check = await database.PlainContextAsync();
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Persistence.WriteFailed),
            (report.Status, report.FatalError?.Code));

        Assert.Equal(
            (ReportStatus.NotStarted, ReportStatus.NotStarted),
            (report.Get(first)
                .Status, report.Get(second)
                .Status));

        Assert.Equal(0, await check.Users.CountAsync(Token));
    }

    [Fact]
    public async Task ImportAsync_WorkbookWithAFailingReleaseOfTheOwnContext_IsTheFatalErrorAndKeepsTheRows()
    {
        // Arrange
        await using var database = await FileDatabase.CreateAsync();
        var target = TabularDatabase
            .ForFactory(new ThrowingDisposeFactory(database.ConnectionString))
            .PrepareInsert<UserDto, User>(
                set: context => context.Users,
                create: dto => User.Create(dto.PersonnelNumber, dto.Email, dto.Name),
                match: TestMaps.UserMatch);

        var sheets = ExcelImport.Create();
        sheets.Add(TabularSheetName.Create("First"), TestMaps.Users, target);
        sheets.Add(TabularSheetName.Create("Second"), TestMaps.Users, target);
        var file = await WorkbookAsync(
            [new UserDto(1, "a@example.org", "Ada")],
            [new UserDto(2, "b@example.org", "Bob")]);

        // Act
        var report = await new ExcelFormat(new ExcelFormatOptions()).ImportAsync(file, sheets.Build(), Token);

        // Assert
        await using var check = await database.PlainContextAsync();
        Assert.Equal(
            (TabularErrorCodes.Persistence.OperationFailed,
                "The own data context of the import could not be released."),
            (report.FatalError?.Code, report.FatalError?.Message));

        Assert.Equal(2, await check.Users.CountAsync(Token));
    }

    /// <summary>Fails the save that records the hash of the read file, which the duplicate gate needs.</summary>
    private sealed class FailHashedImportLogSave : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        ) => eventData.Context!
            .ChangeTracker
            .Entries<TabularImportLog>()
            .Any(entry => entry.State == EntityState.Modified
                && entry.Property(log => log.Hash)
                    .IsModified)
            ? throw new DbUpdateException("The hash of the log could not be saved.")
            : ValueTask.FromResult(result);
    }
}
