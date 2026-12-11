namespace Doka.Tabular.Tests;

/// <summary>
/// Workbook imports into targets: a partial import writes each sheet while it is read; a strict import with own
/// transactions checks each sheet before writing it; a strict import with one shared transaction checks every sheet
/// before the first write. Reading a sheet twice stays within the expansion budget of one read.
/// </summary>
public sealed partial class StreamingImportTests
{
    [Fact]
    public async Task ImportAsync_PartialWorkbook_WritesEachSheetWhileItIsRead()
    {
        // Arrange
        var destination = Destination();

        // Act
        var report = await ImportWorkbookAsync(destination, ImportStrategy.Partial, TestFiles.ExcelInstance.Format);

        // Assert
        Assert.Equal(["read a", "write a", "read b", "write b", "read c", "write c", "read d", "write d"], _log);

        Assert.Equal((ReportStatus.Succeeded, 4L), (report.Status, report.RowsImported));
    }

    [Fact]
    public async Task ImportAsync_StrictWorkbookWithTransactionPerSheet_ChecksEachSheetBeforeWritingIt()
    {
        // Arrange
        var destination = new StreamingDestination<Line>(_log, line => line.Text) { PerSheet = true };

        // Act
        var report = await ImportWorkbookAsync(destination, ImportStrategy.Strict, TestFiles.ExcelInstance.Format);

        // Assert
        Assert.Equal(
            [
                "read a", "read b", "read a", "write a", "read b", "write b",
                "read c", "read d", "read c", "write c", "read d", "write d",
            ],
            _log);

        Assert.Equal((ReportStatus.Succeeded, 4L), (report.Status, report.RowsImported));
    }

    [Fact]
    public async Task ImportAsync_StrictWorkbookWithOneTransaction_ChecksEverySheetBeforeTheFirstWrite()
    {
        // Arrange
        var destination = Destination();

        // Act
        var report = await ImportWorkbookAsync(destination, ImportStrategy.Strict, TestFiles.ExcelInstance.Format);

        // Assert
        Assert.Equal(
            [
                "read a", "read b", "read c", "read d",
                "read a", "write a", "read b", "write b", "read c", "write c", "read d", "write d",
            ],
            _log);

        Assert.Equal((ReportStatus.Succeeded, 4L), (report.Status, report.RowsImported));
    }

    [Fact]
    public async Task ImportAsync_StrictWorkbookWithAnInvalidSecondSheet_WritesNoSheet()
    {
        // Arrange
        var destination = Destination();
        var file = TestFiles.Workbook(("S1", Rows("a", "b")), ("S2", Rows("c", "bad")));

        // Act
        var report = await TestFiles.ExcelInstance.Format.ImportAsync(
            file,
            Sheets(destination),
            new ExcelWorkbookImportOptions { Strategy = ImportStrategy.Strict },
            TestFiles.Token);

        // Assert
        Assert.Equal(["read a", "read b", "read c", "read bad"], _log);
        Assert.Equal((ReportStatus.Failed, 0L), (report.Status, report.RowsImported));
        Assert.Empty(destination.Ends);
    }

    [Fact]
    public async Task ImportAsync_StrictWorkbookWhoseSecondPassFindsANewError_AbandonsEverySheet()
    {
        // Arrange
        var destination = Destination();
        var checks = 0;
        var map = TabularMap
            .For<Line>()
            .Column(x => x.Text, index: 0, configure: column => column.Validate(text => text != "d" || ++checks == 1))
            .Build();

        var definition = ExcelImport.Create();
        var first = definition.Add(TabularSheetName.Create("S1"), map, destination);
        definition.Add(TabularSheetName.Create("S2"), map, destination);

        // Act
        var report = await TestFiles.ExcelInstance.Format.ImportAsync(
            TwoSheets(),
            definition.Build(),
            new ExcelWorkbookImportOptions { Strategy = ImportStrategy.Strict },
            TestFiles.Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, 1L, ReportStatus.Failed),
            (report.Status, report.RowsRejected, report.Get(first)
                .Status));

        Assert.Equal([(false, false), (true, false)], destination.Ends);
    }

    [Fact]
    public async Task ImportAsync_StrictWorkbookAtTheExpansionBudgetOfOneRead_ReadsBothPassesWithinIt()
    {
        // Arrange
        var budget = await SmallestBudgetOfOneReadAsync();
        var destination = Destination();

        // Act
        var report = await ImportWorkbookAsync(destination, ImportStrategy.Strict, Budgeted(budget));

        // Assert
        Assert.Equal((ReportStatus.Succeeded, 4L), (report.Status, report.RowsImported));
    }

    [Fact]
    public async Task ImportAsync_StrictWorkbookBelowTheExpansionBudgetOfOneRead_IsALimitErrorWithoutWriting()
    {
        // Arrange
        var budget = await SmallestBudgetOfOneReadAsync();
        var destination = Destination();

        // Act
        var report = await ImportWorkbookAsync(destination, ImportStrategy.Strict, Budgeted(budget - 1));

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Resource.LimitExceeded),
            (report.Status, report.FatalError?.Code));

        Assert.Empty(destination.Ends);
    }

    private static ExcelFormat Budgeted(
        long budget
    ) => new(new ExcelFormatOptions { MaxExpandedBytes = budget });

    private static MemoryStream TwoSheets() => TestFiles.Workbook(("S1", Rows("a", "b")), ("S2", Rows("c", "d")));

    /// <summary>
    /// The smallest expansion budget with which the workbook imports without target, which reads every part once.
    /// </summary>
    private static async Task<long> SmallestBudgetOfOneReadAsync()
    {
        var map = LoggingMap([]);
        long low = 1;
        var high = 1L << 24;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            var definition = ExcelImport.Create();
            definition.Add(TabularSheetName.Create("S1"), map);
            definition.Add(TabularSheetName.Create("S2"), map);
            var report = await Budgeted(middle)
                .ImportAsync(TwoSheets(), definition.Build(), TestFiles.Token);

            if (report.Status == ReportStatus.Succeeded)
            {
                high = middle;
            }
            else
            {
                low = middle + 1;
            }
        }

        return low;
    }

    private ExcelWorkbookImport Sheets(
        StreamingDestination<Line> destination
    )
    {
        var definition = ExcelImport.Create();
        definition.Add(TabularSheetName.Create("S1"), _map, destination);
        definition.Add(TabularSheetName.Create("S2"), _map, destination);

        return definition.Build();
    }

    private Task<ExcelWorkbookImportReport> ImportWorkbookAsync(
        StreamingDestination<Line> destination,
        ImportStrategy strategy,
        ExcelFormat format
    ) => format.ImportAsync(
        TwoSheets(),
        Sheets(destination),
        new ExcelWorkbookImportOptions { Strategy = strategy },
        TestFiles.Token);
}
