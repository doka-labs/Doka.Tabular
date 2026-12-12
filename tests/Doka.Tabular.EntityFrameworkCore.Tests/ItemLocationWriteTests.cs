using System.Linq;
using Doka.Tabular.Csv;
using Doka.Tabular.Excel;
using Xunit;

namespace Doka.Tabular.EntityFrameworkCore.Tests;

/// <summary>
/// With <c>ReturnItems</c>, an EF Core target lists the committed items with the coordinates of their records when the
/// call requests item locations; without <c>ReturnItems</c> the report holds neither items nor locations. The personnel
/// number 0 passes the map and is rejected by the entity; the number x is rejected while reading.
/// </summary>
public sealed class ItemLocationWriteTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static Stream Rows() => TestMaps.Csv(
        "0,a@example.org,Ada",
        "2,b@example.org,Bob",
        "x,c@example.org,Cy",
        "4,d@example.org,Dan");

    [Fact]
    public async Task ImportAsync_ReturnItemsWithLocations_ListsTheCommittedItemsWithTheirRecords()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(Options(sqlite));

        // Act
        var report = await ImportAsync(
            TestMaps
                .Upsert(TabularDatabase.ForContext(context))
                .WithOptions(new TabularWriteOptions { ReturnItems = true }),
            true);

        // Assert
        Assert.Equal([2, 4], report.Items!.Select(user => user.PersonnelNumber));
        Assert.Equal(
            [(2L, 2L), (4L, 4L)],
            report.ItemLocations!.Select(location => (location.RecordNumber, location.RowNumber)));

        Assert.All(report.ItemLocations!.Zip(report.Items!), pair => Assert.Same(pair.Second, pair.First.Item));
    }

    [Fact]
    public async Task ImportAsync_ReturnItemsWithoutLocations_ReturnsTheItemsOnly()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(Options(sqlite));

        // Act
        var report = await ImportAsync(
            TestMaps
                .Upsert(TabularDatabase.ForContext(context))
                .WithOptions(new TabularWriteOptions { ReturnItems = true }),
            false);

        // Assert
        Assert.Equal(2, report.Items!.Count);
        Assert.Null(report.ItemLocations);
    }

    [Fact]
    public async Task ImportAsync_LocationsWithoutReturnItems_HoldsNeitherItemsNorLocations()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(Options(sqlite));

        // Act
        var report = await ImportAsync(TestMaps.Upsert(TabularDatabase.ForContext(context)), true);

        // Assert
        Assert.Equal(2L, report.RowsImported);
        Assert.Null(report.Items);
        Assert.Null(report.ItemLocations);
    }

    [Fact]
    public async Task ImportAsync_JoinedTransactionWithReturnItemsAndLocations_ListsNoUnconfirmedItem()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(Options(sqlite));
        await using var transaction = await context.Database.BeginTransactionAsync(Token);

        // Act
        var report = await ImportAsync(
            TestMaps
                .Upsert(TabularDatabase.ForContext(context))
                .WithOptions(
                    new TabularWriteOptions
                    {
                        ReturnItems = true,
                        JoinExistingTransaction = true,
                    }),
            true);

        await transaction.CommitAsync(Token);

        // Assert
        Assert.Equal(2L, report.RowsPendingCommit);
        Assert.Empty(report.Items!);
        Assert.Empty(report.ItemLocations!);
    }

    [Fact]
    public async Task ImportAsync_WorkbookWithReturnItemsAndLocations_ListsTheWorksheetRowsInTheSheetReport()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(Options(sqlite));
        var excel = new ExcelFormat(new ExcelFormatOptions());
        var export = ExcelExport.Create();
        export.Add(
            TabularSheetName.Create("Users"),
            [new UserDto(0, "a@example.org", "Ada"), new UserDto(2, "b@example.org", "Bob")],
            TestMaps.Users);

        var file = new MemoryStream();
        await excel.ExportAsync(export.Build(), file, Token);
        file.Position = 0;
        var sheets = ExcelImport.Create();
        var users = sheets.Add(
            TabularSheetName.Create("Users"),
            TestMaps.Users,
            TestMaps
                .Upsert(TabularDatabase.ForContext(context))
                .WithOptions(new TabularWriteOptions { ReturnItems = true }));

        // Act
        var report = await excel.ImportAsync(
            file,
            sheets.Build(),
            new ExcelWorkbookImportOptions
            {
                Strategy = ImportStrategy.Partial,
                IncludeItemLocations = true,
            },
            Token);

        // Assert
        Assert.Equal(
            [(2L, 2L)],
            report.Get(users)
                .ItemLocations!.Select(location => (location.RecordNumber, location.RowNumber)));
    }

    private static Task<ImportReport<UserDto>> ImportAsync(
        TabularImportDestination<UserDto> destination,
        bool locations
    ) => new CsvFormat(new CsvFormatOptions()).ImportAsync(
        Rows(),
        TestMaps.Users,
        destination,
        new CsvImportOptions
        {
            Strategy = ImportStrategy.Partial,
            IncludeItemLocations = locations,
        },
        Token);

    private static async Task<SqliteFile> OpenAsync()
    {
        var sqlite = await SqliteFile.OpenAsync(Token);
        await using var setup = new TabularTestContext(Options(sqlite));
        await setup.Database.EnsureCreatedAsync(Token);

        return sqlite;
    }

    private static DbContextOptions<TabularTestContext> Options(
        SqliteFile sqlite
    ) => new DbContextOptionsBuilder<TabularTestContext>().UseSqlite(sqlite.Connection.ConnectionString)
        .Options;
}
