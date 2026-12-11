namespace Doka.Tabular.Tests;

/// <summary>Rejected-record coordinates through the common import entry point for both formats.</summary>
public sealed class RejectedRecordLocationTests
{
    private static readonly TabularMap<Article> s_map = TabularMap
        .For<Article>()
        .Column(x => x.Number, index: 0)
        .Column(x => x.Stock, index: 1)
        .Build();

    private static readonly object?[][] s_rows = [["A", 1], ["B", "x"], ["D", 3], ["D", 4]];

    public static TheoryData<TabularType, int> TypesAndLimits => new()
    {
        { TabularType.Csv, 0 },
        { TabularType.Csv, 1 },
        { TabularType.Excel, 0 },
        { TabularType.Excel, 1 },
    };

    public static TheoryData<TabularType, bool?, bool?, bool> Precedence => new()
    {
        { TabularType.Csv, true, null, true },
        { TabularType.Csv, null, true, true },
        { TabularType.Csv, true, false, false },
        { TabularType.Csv, null, null, false },
        { TabularType.Excel, true, null, true },
        { TabularType.Excel, null, true, true },
        { TabularType.Excel, true, false, false },
        { TabularType.Excel, null, null, false },
    };

    [Theory]
    [MemberData(nameof(TypesAndLimits))]
    public async Task ImportAsync_RejectedRecordLocationsRequested_ListsEveryRejectionRegardlessOfDetailBudget(
        TabularType type,
        int limit
    )
    {
        // Arrange
        var options = new TabularImportOptions
        {
            Strategy = ImportStrategy.Partial,
            MaxErrorDetails = limit,
            SourceKey = s_map.Key(row => row.Number),
            IncludeRejectedRecordLocations = true,
        };

        // Act
        var report = await TestFiles.Import.ImportAsync(
            TestFiles.Create(type, s_rows),
            type,
            s_map,
            options,
            TestFiles.Token);

        // Assert
        Assert.Equal((3L, limit, 3L - limit), (report.RowsRejected, report.Errors.Count, report.OmittedErrorCount));
        Assert.Equal([new Article("A", 1)], report.Items);
        Assert.Equal(
            [(2L, (long?)2), (3L, 3), (4L, 4)],
            report
                .RejectedRecordLocations
                .OrderBy(record => record.RecordNumber)
                .Select(record => (record.RecordNumber, record.RowNumber)));
    }

    [Theory]
    [MemberData(nameof(Precedence))]
    public async Task ImportAsync_RejectedRecordLocationsSetCommonOrPerFormat_InnerValueWins(
        TabularType type,
        bool? common,
        bool? inner,
        bool listed
    )
    {
        // Arrange
        var options = new TabularImportOptions
        {
            Strategy = ImportStrategy.Partial,
            IncludeRejectedRecordLocations = common,
            Csv = new CsvImportOptions { IncludeRejectedRecordLocations = inner },
            Excel = new ExcelImportOptions { IncludeRejectedRecordLocations = inner },
        };

        // Act
        var report = await TestFiles.Import.ImportAsync(
            TestFiles.Create(type, s_rows),
            type,
            s_map,
            options,
            TestFiles.Token);

        // Assert
        Assert.Equal(1, report.RowsRejected);
        Assert.Equal(
            listed
                ? [2L]
                : [],
            report.RejectedRecordLocations.Select(record => record.RecordNumber));
    }

    private sealed record Article(
        string Number,
        int Stock
    );
}
