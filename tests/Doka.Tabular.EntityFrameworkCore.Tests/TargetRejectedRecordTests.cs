using System.Linq;
using Doka.Tabular.Csv;
using Doka.Tabular.Excel;
using Xunit;

namespace Doka.Tabular.EntityFrameworkCore.Tests;

/// <summary>
/// Rows that an EF Core target rejects with a row error are listed in <c>RejectedRecordLocations</c> when the call
/// requests it, after the records rejected while reading, for CSV, Excel, and workbook imports. The personnel number 0
/// passes the map and is rejected by the entity; the number x is rejected while reading.
/// </summary>
public sealed class TargetRejectedRecordTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ImportAsync_PartialCsvWithLocations_ListsTheTargetRejectionAfterTheReadRejection()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(Options(sqlite));

        // Act
        var report = await new CsvFormat(new CsvFormatOptions()).ImportAsync(
            TestMaps.Csv("0,a@example.org,Ada", "2,b@example.org,Bob", "x,c@example.org,Cy"),
            TestMaps.Users,
            TestMaps.Upsert(TabularDatabase.ForContext(context)),
            new CsvImportOptions
            {
                Strategy = ImportStrategy.Partial,
                IncludeRejectedRecordLocations = true,
            },
            Token);

        // Assert
        Assert.Equal((1L, 2L), (report.RowsImported, report.RowsRejected));
        Assert.Equal(
            [(3L, (long?)3L), (1L, 1L)],
            report.RejectedRecordLocations.Select(record => (record.RecordNumber, record.RowNumber)));
    }

    [Fact]
    public async Task ImportAsync_PartialCsvWithoutLocations_ListsNoRecord()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(Options(sqlite));

        // Act
        var report = await new CsvFormat(new CsvFormatOptions()).ImportAsync(
            TestMaps.Csv("0,a@example.org,Ada", "2,b@example.org,Bob", "x,c@example.org,Cy"),
            TestMaps.Users,
            TestMaps.Upsert(TabularDatabase.ForContext(context)),
            new CsvImportOptions { Strategy = ImportStrategy.Partial },
            Token);

        // Assert
        Assert.Equal((1L, 2L), (report.RowsImported, report.RowsRejected));
        Assert.Empty(report.RejectedRecordLocations);
    }

    [Fact]
    public async Task ImportAsync_StrictCsvWithLocations_ListsTheTargetRejectionAndStoresNothing()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(Options(sqlite));

        // Act
        var report = await new CsvFormat(new CsvFormatOptions()).ImportAsync(
            TestMaps.Csv("1,a@example.org,Ada", "0,b@example.org,Bob"),
            TestMaps.Users,
            TestMaps.Upsert(TabularDatabase.ForContext(context)),
            new CsvImportOptions
            {
                Strategy = ImportStrategy.Strict,
                IncludeRejectedRecordLocations = true,
            },
            Token);

        // Assert
        Assert.Equal((ReportStatus.Failed, 0L, 1L), (report.Status, report.RowsImported, report.RowsRejected));
        Assert.Equal(
            [(2L, (long?)2L)],
            report.RejectedRecordLocations.Select(record => (record.RecordNumber, record.RowNumber)));

        Assert.Equal(0, await context.Users.CountAsync(Token));
    }

    [Fact]
    public async Task ImportAsync_ExcelWithLocations_ListsTheWorksheetRowOfTheTargetRejection()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(Options(sqlite));
        var excel = new ExcelFormat(new ExcelFormatOptions());
        var file = await WorkbookAsync(excel);

        // Act
        var report = await excel.ImportAsync(
            file,
            TestMaps.Users,
            TestMaps.Upsert(TabularDatabase.ForContext(context)),
            new ExcelImportOptions
            {
                Strategy = ImportStrategy.Partial,
                IncludeRejectedRecordLocations = true,
            },
            Token);

        // Assert
        Assert.Equal(
            [(2L, (long?)2L)],
            report.RejectedRecordLocations.Select(record => (record.RecordNumber, record.RowNumber)));
    }

    [Fact]
    public async Task ImportAsync_WorkbookWithLocations_ListsTheTargetRejectionInTheSheetReport()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(Options(sqlite));
        var excel = new ExcelFormat(new ExcelFormatOptions());
        var file = await WorkbookAsync(excel);
        var sheets = ExcelImport.Create();
        var users = sheets.Add(
            TabularSheetName.Create("Users"),
            TestMaps.Users,
            TestMaps.Upsert(TabularDatabase.ForContext(context)));

        // Act
        var report = await excel.ImportAsync(
            file,
            sheets.Build(),
            new ExcelWorkbookImportOptions
            {
                Strategy = ImportStrategy.Partial,
                IncludeRejectedRecordLocations = true,
            },
            Token);

        // Assert
        Assert.Equal(
            [(2L, (long?)2L)],
            report
                .Get(users)
                .RejectedRecordLocations
                .Select(record => (record.RecordNumber, record.RowNumber)));
    }

    [Fact]
    public async Task ImportAsync_WorkbookWithoutLocations_ListsNoRecordInTheSheetReport()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        await using var context = new TabularTestContext(Options(sqlite));
        var excel = new ExcelFormat(new ExcelFormatOptions());
        var file = await WorkbookAsync(excel);
        var sheets = ExcelImport.Create();
        var users = sheets.Add(
            TabularSheetName.Create("Users"),
            TestMaps.Users,
            TestMaps.Upsert(TabularDatabase.ForContext(context)));

        // Act
        var report = await excel.ImportAsync(
            file,
            sheets.Build(),
            new ExcelWorkbookImportOptions { Strategy = ImportStrategy.Partial },
            Token);

        // Assert
        Assert.Equal(
            (1L, 0),
            (report.Get(users)
                .RowsRejected, report.Get(users)
                .RejectedRecordLocations.Count));
    }

    /// <summary>A workbook with the sheet Users without header: user 1, then user 0, which the entity rejects.</summary>
    private static async Task<MemoryStream> WorkbookAsync(
        ExcelFormat excel
    )
    {
        var export = ExcelExport.Create();
        export.Add(
            TabularSheetName.Create("Users"),
            [new UserDto(1, "a@example.org", "Ada"), new UserDto(0, "b@example.org", "Bob")],
            TestMaps.Users);

        var file = new MemoryStream();
        await excel.ExportAsync(export.Build(), file, Token);
        file.Position = 0;

        return file;
    }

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
