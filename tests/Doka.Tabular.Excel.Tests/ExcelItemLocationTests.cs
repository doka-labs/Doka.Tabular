using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Excel.Tests;

/// <summary>Item locations of single-sheet and workbook imports name the worksheet row of each returned record.</summary>
public sealed class ExcelItemLocationTests
{
    private static readonly TabularMap<Article> s_map = TabularMap
        .For<Article>()
        .Column(x => x.Number, index: 0)
        .Column(x => x.Stock, index: 1)
        .Build();

    public static TheoryData<bool?, bool?, bool> WorkbookPrecedence => new()
    {
        { true, null, true },
        { null, true, true },
        { false, true, false },
        { null, null, false },
    };

    [Fact]
    public async Task ImportAsync_SheetFromSecondRowWithRejectedRecord_ListsTheWorksheetRowsOfTheReturnedItems()
    {
        // Arrange
        var input = Workbook(("Sheet1", [["Title"], ["A", 1], ["B", "x"], ["C", 3]]));

        // Act
        var report = await new ExcelFormat(new ExcelFormatOptions()).ImportAsync(
            input,
            s_map,
            new ExcelImportOptions
            {
                Strategy = ImportStrategy.Partial,
                StartRow = 2,
                IncludeItemLocations = true,
            },
            Token);

        // Assert
        Assert.Equal([new Article("A", 1), new Article("C", 3)], report.Items);
        Assert.Equal(
            [(1L, 2L), (3L, 4L)],
            report.ItemLocations!.Select(location => (location.RecordNumber, location.RowNumber)));

        Assert.All(report.ItemLocations!.Zip(report.Items!), pair => Assert.Same(pair.Second, pair.First.Item));
    }

    [Theory]
    [MemberData(nameof(WorkbookPrecedence))]
    public async Task ImportAsync_WorkbookItemLocations_EachSheetResultListsItsOwnItems(
        bool? workbook,
        bool? formatDefault,
        bool listed
    )
    {
        // Arrange
        var format = new ExcelFormat(
            new ExcelFormatOptions { Import = new ExcelImportOptions { IncludeItemLocations = formatDefault } });

        var input = Workbook(("First", [["A", "x"], ["B", 2]]), ("Second", [["C", 1], ["D", "y"], ["E", 3]]));
        var definition = ExcelImport.Create();
        var first = definition.Add(TabularSheetName.Create("First"), s_map);
        var second = definition.Add(TabularSheetName.Create("Second"), s_map);

        // Act
        var report = await format.ImportAsync(
            input,
            definition.Build(),
            new ExcelWorkbookImportOptions
            {
                Strategy = ImportStrategy.Partial,
                IncludeItemLocations = workbook,
            },
            Token);

        // Assert
        Assert.Equal(
            listed
                ? [(2L, 2L)]
                : null,
            report
                .Get(first)
                .ItemLocations
                ?.Select(location => (location.RecordNumber, location.RowNumber)));

        Assert.Equal(
            listed
                ? [(1L, 1L), (3L, 3L)]
                : null,
            report
                .Get(second)
                .ItemLocations
                ?.Select(location => (location.RecordNumber, location.RowNumber)));
    }

    [Fact]
    public async Task ImportAsync_StrictWorkbookWithAnInvalidSheet_ReleasesNoLocationOfAnySheet()
    {
        // Arrange
        var input = Workbook(("First", [["A", 1]]), ("Second", [["B", "x"]]));
        var definition = ExcelImport.Create();
        var first = definition.Add(TabularSheetName.Create("First"), s_map);
        var second = definition.Add(TabularSheetName.Create("Second"), s_map);

        // Act
        var report = await new ExcelFormat(new ExcelFormatOptions()).ImportAsync(
            input,
            definition.Build(),
            new ExcelWorkbookImportOptions
            {
                Strategy = ImportStrategy.Strict,
                IncludeItemLocations = true,
            },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Empty(
            report.Get(first)
                .ItemLocations!);

        Assert.Empty(
            report.Get(second)
                .ItemLocations!);
    }

    private sealed record Article(
        string Number,
        int Stock
    );
}
