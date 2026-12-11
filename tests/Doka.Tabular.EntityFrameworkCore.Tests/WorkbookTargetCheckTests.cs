using Doka.Tabular.Excel;
using Xunit;

namespace Doka.Tabular.EntityFrameworkCore.Tests;

/// <summary>
/// The write targets of one workbook must agree on their transactions: one TransactionPerSheet setting, and one
/// database for a strict import that is atomic over all sheets; a strict failure also fails sheets without target.
/// </summary>
public sealed class WorkbookTargetCheckTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ImportAsync_TargetsWithDifferentTransactionPerSheet_IsAConfigurationErrorBeforeWriting()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        var database = TabularDatabase.ForFactory(Factory(sqlite));
        var first = Insert(database);
        var second = Insert(database)
            .WithOptions(new TabularWriteOptions { TransactionPerSheet = true });

        // Act
        var report = await ImportAsync(first, second, ImportStrategy.Partial);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Configuration.Invalid,
                "All write targets of a workbook must use the same TransactionPerSheet setting."),
            (report.Status, Assert.Single(report.Errors)
                .Code, report.Errors[0].Message));

        Assert.Equal(0, await UsersAsync(sqlite));
    }

    [Fact]
    public async Task ImportAsync_StrictWorkbookOverTwoDatabases_IsAConfigurationErrorBeforeWriting()
    {
        // Arrange
        await using var one = await OpenAsync();
        await using var two = await OpenAsync();
        var first = Insert(TabularDatabase.ForFactory(Factory(one)));
        var second = Insert(TabularDatabase.ForFactory(Factory(two)));

        // Act
        var report = await ImportAsync(first, second, ImportStrategy.Strict);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed,
                "A strict workbook import whose write targets do not share one transaction cannot be atomic; use write targets with one shared transaction or TransactionPerSheet."),
            (report.Status, Assert.Single(report.Errors)
                .Message));

        Assert.Equal((0, 0), (await UsersAsync(one), await UsersAsync(two)));
    }

    [Fact]
    public async Task ImportAsync_StrictWorkbookOverTwoDatabasesWithTransactionPerSheet_WritesEachSheet()
    {
        // Arrange
        await using var one = await OpenAsync();
        await using var two = await OpenAsync();
        var perSheet = new TabularWriteOptions { TransactionPerSheet = true };
        var first = Insert(TabularDatabase.ForFactory(Factory(one)))
            .WithOptions(perSheet);

        var second = Insert(TabularDatabase.ForFactory(Factory(two)))
            .WithOptions(perSheet);

        // Act
        var report = await ImportAsync(first, second, ImportStrategy.Strict);

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 2L), (report.Status, report.RowsImported));
        Assert.Equal((1, 1), (await UsersAsync(one), await UsersAsync(two)));
    }

    [Fact]
    public async Task ImportAsync_StrictWriteFailureOfALaterSheet_FailsTheEarlierSheetWithoutTarget()
    {
        // Arrange
        await using var sqlite = await OpenAsync();
        var excel = new ExcelFormat(new ExcelFormatOptions());
        var file = await WorkbookAsync(excel);
        var sheets = ExcelImport.Create();
        var first = sheets.Add(TabularSheetName.Create("First"), TestMaps.Users);
        var second = sheets.Add(
            TabularSheetName.Create("Second"),
            TestMaps.Users,
            TabularDatabase
                .ForFactory(Factory(sqlite))
                .PrepareInsert(
                    set: context => context.Users,
                    create: _ => throw new FormatException(),
                    match: TestMaps.UserMatch));

        // Act
        var report = await excel.ImportAsync(
            file,
            sheets.Build(),
            new ExcelWorkbookImportOptions { Strategy = ImportStrategy.Strict },
            Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Callback.Failed, ReportStatus.Failed, ReportStatus.Failed),
            (report.Status, report.FatalError?.Code, report.Get(first)
                .Status, report.Get(second)
                .Status));

        Assert.Equal(0, await UsersAsync(sqlite));
    }

    private static async Task<ExcelWorkbookImportReport> ImportAsync(
        TabularWriteTarget<UserDto> first,
        TabularWriteTarget<UserDto> second,
        ImportStrategy strategy
    )
    {
        var excel = new ExcelFormat(new ExcelFormatOptions());
        var file = await WorkbookAsync(excel);
        var sheets = ExcelImport.Create();
        sheets.Add(TabularSheetName.Create("First"), TestMaps.Users, first);
        sheets.Add(TabularSheetName.Create("Second"), TestMaps.Users, second);

        return await excel.ImportAsync(
            file,
            sheets.Build(),
            new ExcelWorkbookImportOptions { Strategy = strategy },
            Token);
    }

    private static async Task<MemoryStream> WorkbookAsync(
        ExcelFormat excel
    )
    {
        var export = ExcelExport.Create();
        export.Add(TabularSheetName.Create("First"), [new UserDto(1, "a@example.org", "Ada")], TestMaps.Users);
        export.Add(TabularSheetName.Create("Second"), [new UserDto(2, "b@example.org", "Bob")], TestMaps.Users);
        var file = new MemoryStream();
        await excel.ExportAsync(export.Build(), file, Token);
        file.Position = 0;

        return file;
    }

    private static TabularWriteTarget<UserDto, User> Insert(
        TabularDatabase<TabularTestContext> database
    ) => database.PrepareInsert<UserDto, User>(
        set: context => context.Users,
        create: dto => User.Create(dto.PersonnelNumber, dto.Email, dto.Name),
        match: TestMaps.UserMatch);

    private static async Task<int> UsersAsync(
        SqliteFile sqlite
    )
    {
        await using var check = Factory(sqlite)
            .CreateDbContext();

        return await check.Users.CountAsync(Token);
    }

    private static async Task<SqliteFile> OpenAsync()
    {
        var sqlite = await SqliteFile.OpenAsync(Token);
        await using var setup = Factory(sqlite)
            .CreateDbContext();

        await setup.Database.EnsureCreatedAsync(Token);

        return sqlite;
    }

    private static OptionsContextFactory Factory(
        SqliteFile sqlite
    ) => new(
        new DbContextOptionsBuilder<TabularTestContext>().UseSqlite(sqlite.Connection.ConnectionString)
            .Options);
}
