using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Excel.Tests;

/// <summary>Rejected-record coordinates of single-sheet and workbook imports.</summary>
public sealed class ExcelRejectedRecordTests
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ImportAsync_RejectedRecordLocationsPerCall_ListWorksheetRowsAndOverrideTheFormatDefault(
        bool capture
    )
    {
        // Arrange
        var format = new ExcelFormat(
            new ExcelFormatOptions
            {
                Import = new ExcelImportOptions { IncludeRejectedRecordLocations = !capture },
            });

        var input = Workbook(("Sheet1", [["Title"], ["A", 1], ["B", "x"], ["C", 3], ["D", "y"]]));

        // Act
        var report = await format.ImportAsync(
            input,
            s_map,
            new ExcelImportOptions
            {
                Strategy = ImportStrategy.Partial,
                StartRow = 2,
                MaxErrorDetails = 0,
                IncludeRejectedRecordLocations = capture,
            },
            Token);

        // Assert
        Assert.Equal((2L, 0, 2L), (report.RowsRejected, report.Errors.Count, report.OmittedErrorCount));
        Assert.Equal([new Article("A", 1), new Article("C", 3)], report.Items);
        Assert.Equal(
            capture
                ? [(2L, 3), (4L, 5)]
                : [],
            report.RejectedRecordLocations.Select(record => (record.RecordNumber, record.RowNumber)));
    }

    [Theory]
    [MemberData(nameof(WorkbookPrecedence))]
    public async Task ImportAsync_WorkbookRejectedRecordLocations_EachSheetResultListsItsOwnRecords(
        bool? workbook,
        bool? formatDefault,
        bool listed
    )
    {
        // Arrange
        var format = new ExcelFormat(
            new ExcelFormatOptions
            {
                Import = new ExcelImportOptions { IncludeRejectedRecordLocations = formatDefault },
            });

        var input = Workbook(
            ("First", [["A", "x"], ["B", 2]]),
            ("Second", [["C", 1], ["D", "y"], ["E", "z"]]));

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
                IncludeRejectedRecordLocations = workbook,
            },
            Token);

        // Assert
        Assert.Equal(3, report.RowsRejected);
        Assert.Equal(
            [new Article("B", 2)],
            report.Get(first)
                .Items);

        Assert.Equal(
            [new Article("C", 1)],
            report.Get(second)
                .Items);

        Assert.Equal(
            listed
                ? [(1L, 1)]
                : [],
            report
                .Get(first)
                .RejectedRecordLocations
                .Select(record => (record.RecordNumber, record.RowNumber)));

        Assert.Equal(
            listed
                ? [(2L, 2), (3L, 3)]
                : [],
            report
                .Get(second)
                .RejectedRecordLocations
                .Select(record => (record.RecordNumber, record.RowNumber)));
    }

    private sealed record Article(
        string Number,
        int Stock
    );
}
