using System.Linq;
using System.Text;
using Doka.Tabular.Csv;
using Xunit;

namespace Doka.Tabular.EntityFrameworkCore.Tests;

/// <summary>
/// An import into the database writes while the file is read: a partial import without source key commits each group
/// before the next rows are read; a strict import checks the whole file first and then writes it in one transaction.
/// A failure of the input keeps the committed groups and rolls back the open one. A second connection counts the
/// stored users each time the map checks a row.
/// </summary>
public sealed class StreamingWriteTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ImportAsync_PartialWithoutSourceKey_CommitsEachGroupBeforeTheNextRowsAreRead()
    {
        // Arrange
        await using var database = await CreateAsync();
        List<int> stored = [];
        var target = Insert(database)
            .WithOptions(
                new TabularWriteOptions
                {
                    CommitGroupSize = 2,
                    ReturnItems = true,
                });

        // Act
        var report = await new CsvFormat(new CsvFormatOptions()).ImportAsync(
            TestMaps.Csv([.. TestMaps.Rows(5)]),
            CountingMap(database, stored),
            target,
            new CsvImportOptions { Strategy = ImportStrategy.Partial },
            Token);

        // Assert
        Assert.Equal([0, 0, 2, 2, 4], stored);
        Assert.Equal((ReportStatus.Succeeded, 5L, 5), (report.Status, report.RowsImported, await CountAsync(database)));

        Assert.Equal([1, 2, 3, 4, 5], report.Items!.Select(user => user.PersonnelNumber));
    }

    [Fact]
    public async Task ImportAsync_Strict_ChecksEveryRowThenWritesThemInOneTransaction()
    {
        // Arrange
        await using var database = await CreateAsync();
        List<int> stored = [];

        // Act
        var report = await new CsvFormat(new CsvFormatOptions()).ImportAsync(
            TestMaps.Csv([.. TestMaps.Rows(3)]),
            CountingMap(database, stored),
            Insert(database),
            new CsvImportOptions { Strategy = ImportStrategy.Strict },
            Token);

        // Assert
        Assert.Equal([0, 0, 0, 0, 0, 0], stored);
        Assert.Equal((ReportStatus.Succeeded, 3L, 3), (report.Status, report.RowsImported, await CountAsync(database)));
    }

    [Fact]
    public async Task ImportAsync_InputFailingWhileWriting_KeepsTheCommittedGroupsAndRollsBackTheOpenOne()
    {
        // Arrange
        await using var database = await CreateAsync();

        // WHY: The last record ends only at the end of the input, so the failing read comes after the fourth row.
        var input = new LostConnectionStream(Encoding.UTF8.GetBytes(string.Join("\r\n", TestMaps.Rows(5))));

        // Act
        var report = await new CsvFormat(new CsvFormatOptions()).ImportAsync(
            input,
            TestMaps.Users,
            Insert(database)
                .WithOptions(new TabularWriteOptions { CommitGroupSize = 3 }),
            new CsvImportOptions { Strategy = ImportStrategy.Partial },
            Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Io.Failed, 3L, 3),
            (report.Status, report.FatalError?.Code, report.RowsImported, await CountAsync(database)));
    }

    [Fact]
    public async Task ImportAsync_InputEndingWhileWriting_CommitsTheLastGroup()
    {
        // Arrange
        await using var database = await CreateAsync();

        // Act
        var report = await new CsvFormat(new CsvFormatOptions()).ImportAsync(
            new MemoryStream(Encoding.UTF8.GetBytes(string.Join("\r\n", TestMaps.Rows(5)))),
            TestMaps.Users,
            Insert(database)
                .WithOptions(new TabularWriteOptions { CommitGroupSize = 3 }),
            new CsvImportOptions { Strategy = ImportStrategy.Partial },
            Token);

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 5L, 5), (report.Status, report.RowsImported, await CountAsync(database)));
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
            create: dto => User.Create(dto.PersonnelNumber, dto.Email, dto.Name));

    private static async Task<int> CountAsync(
        SqliteFile database
    )
    {
        await using var check = new TabularTestContext(Options(database.Connection.ConnectionString));

        return await check.Users.CountAsync(Token);
    }

    /// <summary>The user map; checking a personnel number records how many users another connection sees stored.</summary>
    private static TabularMap<UserDto> CountingMap(
        SqliteFile database,
        List<int> stored
    ) => TabularMap
        .For<UserDto>()
        .Column(
            x => x.PersonnelNumber,
            index: 0,
            configure: column => column.Validate(_ =>
            {
                using var check = new TabularTestContext(Options(database.Connection.ConnectionString));
                stored.Add(check.Users.Count());

                return true;
            }))
        .Column(x => x.Email, index: 1)
        .Column(x => x.Name, index: 2)
        .Build();

    /// <summary>A forward-only stream that returns its bytes and then fails like a lost connection.</summary>
    private sealed class LostConnectionStream : MemoryStream
    {
        public LostConnectionStream(
            byte[] content
        ) : base(content, writable: false) { }

        public override bool CanSeek => false;

        public override ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default
        ) => Position == Length
            ? throw new IOException("The connection was lost.")
            : base.ReadAsync(buffer, cancellationToken);
    }
}
