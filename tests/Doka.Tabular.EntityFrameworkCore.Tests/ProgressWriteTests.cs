using System.Linq;
using Doka.Tabular.Csv;
using Xunit;

namespace Doka.Tabular.EntityFrameworkCore.Tests;

/// <summary>
/// An import into the database reports the committed rows after each commit group: a partial import after every
/// group, a strict one after its single commit, and the final report equals the report counters.
/// </summary>
public sealed class ProgressWriteTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ImportAsync_PartialInGroupsOfTwo_ReportsTheCommittedRowsAfterEachGroup()
    {
        // Arrange
        await using var database = await CreateAsync();
        var progress = new RecordingProgress();

        // Act
        var report = await new CsvFormat(new CsvFormatOptions()).ImportAsync(
            TestMaps.Csv([.. TestMaps.Rows(5)]),
            TestMaps.Users,
            Insert(database)
                .WithOptions(new TabularWriteOptions { CommitGroupSize = 2 }),
            new CsvImportOptions
            {
                Strategy = ImportStrategy.Partial,
                Progress = progress,
            },
            Token);

        // Assert
        Assert.Equal(
            [
                TabularProgressPhase.Writing, TabularProgressPhase.Writing, TabularProgressPhase.Writing,
                TabularProgressPhase.Writing, TabularProgressPhase.Completed,
            ],
            progress.Reports.Select(item => item.Phase));

        Assert.Equal([0L, 2L, 4L, 5L, 5L], progress.Reports.Select(item => item.RowsWritten));
        Assert.Equal((ReportStatus.Succeeded, 5L, 5), (report.Status, report.RowsImported, await CountAsync(database)));
    }

    [Fact]
    public async Task ImportAsync_PartialWithARowTheDatabaseRejects_CountsTheRejectionInTheGroupReport()
    {
        // Arrange
        await using var database = await CreateAsync();
        var progress = new RecordingProgress();

        // Act
        var report = await new CsvFormat(new CsvFormatOptions()).ImportAsync(
            TestMaps.Csv("1,a@example.org,Ada", "0,b@example.org,Bob", "2,c@example.org,Cy"),
            TestMaps.Users,
            Insert(database)
                .WithOptions(new TabularWriteOptions { CommitGroupSize = 2 }),
            new CsvImportOptions
            {
                Strategy = ImportStrategy.Partial,
                Progress = progress,
            },
            Token);

        // Assert
        Assert.Equal([0L, 1L, 1L], progress.Reports.Select(item => item.RowsRejected));
        Assert.Equal([0L, 2L, 2L], progress.Reports.Select(item => item.RowsWritten));
        Assert.Equal((2L, 1L), (report.RowsImported, report.RowsRejected));
    }

    [Fact]
    public async Task ImportAsync_Strict_ReportsCheckingThenTheSingleCommit()
    {
        // Arrange
        await using var database = await CreateAsync();
        var progress = new RecordingProgress();

        // Act
        var report = await new CsvFormat(new CsvFormatOptions()).ImportAsync(
            TestMaps.Csv([.. TestMaps.Rows(3)]),
            TestMaps.Users,
            Insert(database),
            new CsvImportOptions
            {
                Strategy = ImportStrategy.Strict,
                Progress = progress,
            },
            Token);

        // Assert
        Assert.Equal(
            [
                TabularProgressPhase.Checking, TabularProgressPhase.Writing, TabularProgressPhase.Writing,
                TabularProgressPhase.Completed,
            ],
            progress.Reports.Select(item => item.Phase));

        Assert.Equal([0L, 0L, 3L, 3L], progress.Reports.Select(item => item.RowsWritten));
        Assert.Equal((ReportStatus.Succeeded, 3L), (report.Status, report.RowsImported));
    }

    private static async Task<SqliteFile> CreateAsync()
    {
        var database = await SqliteFile.OpenAsync(Token);
        await using var setup = new TabularTestContext(Options(database.Connection.ConnectionString));
        await setup.Database.EnsureCreatedAsync(Token);

        return database;
    }

    private static DbContextOptions<TabularTestContext> Options(
        string connectionString
    ) => new DbContextOptionsBuilder<TabularTestContext>().UseSqlite(connectionString)
        .Options;

    private static TabularWriteTarget<UserDto, User> Insert(
        SqliteFile database
    ) => TabularDatabase
        .ForFactory(new OptionsContextFactory(Options(database.Connection.ConnectionString)))
        .PrepareInsert<UserDto, User>(
            set: context => context.Users,
            create: dto => User.Create(dto.PersonnelNumber, dto.Email, dto.Name),
            errors: errors => errors.Expect<InvalidUserException>(TestMaps.UserInvalid));

    private static async Task<int> CountAsync(
        SqliteFile database
    )
    {
        await using var check = new TabularTestContext(Options(database.Connection.ConnectionString));

        return await check.Users.CountAsync(Token);
    }

    /// <summary>A progress that keeps every report in the order the call made it, on the thread of the call.</summary>
    private sealed class RecordingProgress : IProgress<TabularProgress>
    {
        public List<TabularProgress> Reports { get; } = [];

        public void Report(
            TabularProgress value
        ) => Reports.Add(value);
    }
}
