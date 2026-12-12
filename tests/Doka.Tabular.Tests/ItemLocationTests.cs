namespace Doka.Tabular.Tests;

/// <summary>
/// Item locations through the common import entry point for both formats: every returned item with the coordinates
/// of its record, the same instances as in <c>Items</c>, and <see langword="null" /> where the call did not request
/// them or the report holds no items.
/// </summary>
public sealed class ItemLocationTests
{
    private static readonly TabularMap<Article> s_map = TabularMap
        .For<Article>()
        .Column(x => x.Number, index: 0)
        .Column(x => x.Stock, index: 1)
        .Build();

    private static readonly object?[][] s_rows = [["A", 1], ["B", "x"], ["C", 3]];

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

    private static Task<ImportReport<Article>> ImportAsync(
        TabularType type,
        object?[][] rows,
        TabularImportOptions options
    ) => TestFiles.Import.ImportAsync(TestFiles.Create(type, rows), type, s_map, options, TestFiles.Token);

    private static IEnumerable<(long RecordNumber, long RowNumber)> Coordinates(
        ImportReport<Article> report
    ) => report.ItemLocations!.Select(location => (location.RecordNumber, location.RowNumber));

    [Theory]
    [MemberData(nameof(TestFiles.Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_PartialWithItemLocations_ListsEachReturnedItemWithItsRecord(
        TabularType type
    )
    {
        // Act
        var report = await ImportAsync(
            type,
            s_rows,
            new TabularImportOptions
            {
                Strategy = ImportStrategy.Partial,
                IncludeItemLocations = true,
            });

        // Assert
        Assert.Equal([new Article("A", 1), new Article("C", 3)], report.Items);
        Assert.Equal([(1L, 1L), (3L, 3L)], Coordinates(report));
        Assert.All(report.ItemLocations!.Zip(report.Items!), pair => Assert.Same(pair.Second, pair.First.Item));
    }

    [Theory]
    [MemberData(nameof(TestFiles.Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_SourceKeyWithDuplicates_ListsOnlyTheItemsTheKeyCheckKept(
        TabularType type
    )
    {
        // Act
        var report = await ImportAsync(
            type,
            [["A", 1], ["D", 2], ["C", 3], ["D", 4]],
            new TabularImportOptions
            {
                Strategy = ImportStrategy.Partial,
                SourceKey = s_map.Key(row => row.Number),
                IncludeItemLocations = true,
            });

        // Assert
        Assert.Equal([new Article("A", 1), new Article("C", 3)], report.Items);
        Assert.Equal([(1L, 1L), (3L, 3L)], Coordinates(report));
    }

    [Theory]
    [MemberData(nameof(Precedence))]
    public async Task ImportAsync_ItemLocationsSetCommonOrPerFormat_InnerValueWins(
        TabularType type,
        bool? common,
        bool? inner,
        bool listed
    )
    {
        // Act
        var report = await ImportAsync(
            type,
            s_rows,
            new TabularImportOptions
            {
                Strategy = ImportStrategy.Partial,
                IncludeItemLocations = common,
                Csv = new CsvImportOptions { IncludeItemLocations = inner },
                Excel = new ExcelImportOptions { IncludeItemLocations = inner },
            });

        // Assert
        Assert.Equal(2, report.Items!.Count);
        Assert.Equal(listed, report.ItemLocations is not null);
    }

    [Theory]
    [MemberData(nameof(TestFiles.Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_ItemLocationsNotRequested_IsNullWhileItemsAreReturned(
        TabularType type
    )
    {
        // Act
        var report = await ImportAsync(type, s_rows, new TabularImportOptions { Strategy = ImportStrategy.Partial });

        // Assert
        Assert.Equal(2, report.Items!.Count);
        Assert.Null(report.ItemLocations);
    }

    [Theory]
    [MemberData(nameof(TestFiles.Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_StrictWithALaterDataError_ReleasesNeitherItemsNorLocations(
        TabularType type
    )
    {
        // Act
        var report = await ImportAsync(
            type,
            s_rows,
            new TabularImportOptions
            {
                Strategy = ImportStrategy.Strict,
                IncludeItemLocations = true,
            });

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Empty(report.Items!);
        Assert.Empty(report.ItemLocations!);
    }

    [Theory]
    [MemberData(nameof(TestFiles.Types), MemberType = typeof(TestFiles))]
    public async Task ImportAsync_BatchDestinationWithItemLocations_HasNoLocationsLikeItHasNoItems(
        TabularType type
    )
    {
        // Arrange
        var writer = new RecordingBatchWriter<Article>();

        // Act
        var report = await TestFiles.Import.ImportAsync(
            TestFiles.Create(type, s_rows),
            type,
            s_map,
            TabularBatchDestination.For(writer, new TabularBatchOptions { BatchSize = 2 }),
            new TabularImportOptions
            {
                Strategy = ImportStrategy.Partial,
                IncludeItemLocations = true,
            },
            TestFiles.Token);

        // Assert
        Assert.Equal(2, report.RowsImported);
        Assert.Null(report.Items);
        Assert.Null(report.ItemLocations);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ImportAsync_FormatNotPrepared_ListsNoLocationAndKeepsTheRequestedShape(
        bool requested
    )
    {
        // Act
        var report = await new TabularImport(TestFiles.ExcelInstance.Format).ImportAsync(
            TestInput.Utf8("A,1"),
            TabularType.Csv,
            s_map,
            new TabularImportOptions { IncludeItemLocations = requested },
            TestFiles.Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Empty(report.Items!);
        Assert.Equal(requested, report.ItemLocations is { Count: 0 });
        Assert.Equal(!requested, report.ItemLocations is null);
    }

    private sealed record Article(
        string Number,
        int Stock
    );
}
