using System.Data.Common;
using System.Linq;
using Doka.Tabular.Csv;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace Doka.Tabular.EntityFrameworkCore.Tests;

/// <summary>
/// A context is reserved for one import call at a time, whichever description hands it out: a second call on the same
/// instance fails before writing, while sequential calls and calls on other contexts import normally.
/// </summary>
public sealed class ContextReservationTests
{
    private static readonly CsvFormat s_csv = new(new CsvFormatOptions());

    private static readonly CsvImportOptions s_partial = new() { Strategy = ImportStrategy.Partial };

    private static readonly TabularWriteOptions s_groupOfOne = new() { CommitGroupSize = 1 };

    private static readonly TabularWriteOptions s_joined = new() { JoinExistingTransaction = true };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ImportAsync_JoinedImportOnAnotherDescriptionOfTheRunningContext_FailsAndLeavesItsRowOut()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        var nested = new ImportOnSecondRow();
        await using var context = new TabularTestContext(
            Builder(sqlite)
                .AddInterceptors(nested)
                .Options);

        nested.Import = running => ImportAsync(
            TestMaps
                .Upsert(TabularDatabase.ForContext(running))
                .WithOptions(s_joined),
            TestMaps.Rows(1, start: 50));

        var target = TestMaps
            .Upsert(TabularDatabase.ForContext(context))
            .WithOptions(s_groupOfOne);

        // Act
        var report = await ImportAsync(target, TestMaps.Rows(3));

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 3L), (report.Status, report.RowsImported));
        AssertReservationError(Assert.IsType<ImportReport<UserDto>>(nested.Report));
        Assert.Equal([1, 2, 3], await PersonnelNumbersAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_FactoryHandingOutTheRunningContext_FailsAndKeepsTheContextUsable()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        var nested = new ImportOnSecondRow();
        await using var context = new TabularTestContext(
            Builder(sqlite)
                .AddInterceptors(nested)
                .Options);

        nested.Import = running => ImportAsync(
            TestMaps.Upsert(TabularDatabase.ForFactory(_ => Task.FromResult(running))),
            TestMaps.Rows(1, start: 50));

        var target = TestMaps
            .Upsert(TabularDatabase.ForContext(context))
            .WithOptions(s_groupOfOne);

        // Act
        var report = await ImportAsync(target, TestMaps.Rows(3));

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 3L), (report.Status, report.RowsImported));
        AssertReservationError(Assert.IsType<ImportReport<UserDto>>(nested.Report));
        Assert.Equal([1, 2, 3], await PersonnelNumbersAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_AnotherDescriptionAfterAFinishedImport_Imports()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(
            Builder(sqlite)
                .Options);

        var first = await ImportAsync(TestMaps.Upsert(TabularDatabase.ForContext(context)), TestMaps.Rows(2));
        var target = TestMaps.Upsert(TabularDatabase.ForContext(context));

        // Act
        var report = await ImportAsync(target, TestMaps.Rows(1, start: 50));

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 2L), (first.Status, first.RowsImported));
        Assert.Equal((ReportStatus.Succeeded, 1L), (report.Status, report.RowsImported));
        Assert.Equal([1, 2, 50], await PersonnelNumbersAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_ImportOnAnotherContextWhileOneRuns_ImportsBoth()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var otherSqlite = await OpenAsync();
        var nested = new ImportOnSecondRow();
        await using var context = new TabularTestContext(
            Builder(sqlite)
                .AddInterceptors(nested)
                .Options);

        await using var otherContext = new TabularTestContext(
            Builder(otherSqlite)
                .Options);

        nested.Context = otherContext;
        nested.Import = other => ImportAsync(
            TestMaps.Upsert(TabularDatabase.ForContext(other)),
            TestMaps.Rows(1, start: 50));

        var target = TestMaps
            .Upsert(TabularDatabase.ForContext(context))
            .WithOptions(s_groupOfOne);

        // Act
        var report = await ImportAsync(target, TestMaps.Rows(3));

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 3L), (report.Status, report.RowsImported));
        var other = Assert.IsType<ImportReport<UserDto>>(nested.Report);
        Assert.Equal((ReportStatus.Succeeded, 1L), (other.Status, other.RowsImported));
        Assert.Equal([1, 2, 3], await PersonnelNumbersAsync(sqlite));
        Assert.Equal([50], await PersonnelNumbersAsync(otherSqlite));
    }

    private static Task<ImportReport<UserDto>> ImportAsync(
        TabularWriteTarget<UserDto> target,
        IEnumerable<string> rows
    ) => s_csv.ImportAsync(TestMaps.Csv([.. rows]), TestMaps.Users, target, s_partial, Token);

    private static void AssertReservationError(
        ImportReport<UserDto> report
    )
    {
        Assert.Equal((ReportStatus.Failed, 0L), (report.Status, report.RowsImported));
        var error = Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Configuration.Invalid, error.Code);
        Assert.Equal("The passed context is used by another import call.", error.Message);
    }

    private static async Task<SqliteFile> OpenAsync()
    {
        var sqlite = await SqliteFile.OpenAsync(Token);
        await using var context = new TabularTestContext(
            Builder(sqlite)
                .Options);

        await context.Database.EnsureCreatedAsync(Token);

        return sqlite;
    }

    private static async Task<List<int>> PersonnelNumbersAsync(
        SqliteFile sqlite
    )
    {
        await using var context = new TabularTestContext(
            Builder(sqlite)
                .Options);

        return await context
            .Users
            .Select(user => user.PersonnelNumber)
            .Order()
            .ToListAsync(Token);
    }

    private static DbContextOptionsBuilder<TabularTestContext> Builder(
        SqliteFile sqlite
    ) => new DbContextOptionsBuilder<TabularTestContext>().UseSqlite(sqlite.Connection);

    /// <summary>
    /// Starts a further import once, before the second read of users, which looks up the second row while the first
    /// import still runs and the context has no pending changes.
    /// </summary>
    private sealed class ImportOnSecondRow : DbCommandInterceptor
    {
        private int _reads;

        /// <summary>The context the further import receives; the running context when not set.</summary>
        public TabularTestContext? Context { get; set; }

        public Func<TabularTestContext, Task<ImportReport<UserDto>>>? Import { get; set; }

        public ImportReport<UserDto>? Report { get; private set; }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default
        )
        {
            // WHY: The further import reads through the same context; only the second read of the first import starts it.
            if (command.CommandText.Contains("FROM \"Users\"", StringComparison.Ordinal)
                && ++_reads == 2)
            {
                var context = Context ?? Assert.IsType<TabularTestContext>(eventData.Context);
                Report = await Assert
                    .IsType<Func<TabularTestContext, Task<ImportReport<UserDto>>>>(Import, exactMatch: false)(context);
            }

            return result;
        }
    }
}
