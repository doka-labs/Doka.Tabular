namespace Doka.Tabular.Csv.Tests;

/// <summary>
/// Item locations of a CSV import name the line where each returned record starts, past a header, an ignored empty
/// line, a record over two lines, and a rejected record, so that a consumer can point back to the file.
/// </summary>
public sealed class CsvItemLocationTests
{
    private const string Input = "Number,Stock\nA,1\n\n\"B\nb\",2\nC,x\nD,4\n";

    private static readonly TabularMap<Article> s_map = TabularMap
        .For<Article>()
        .Column(x => x.Number, index: 0, configure: c => c.Header("Number"))
        .Column(x => x.Stock, index: 1, configure: c => c.Header("Stock"))
        .Build();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ImportAsync_PartialWithHeaderEmptyLineMultilineAndRejectedRecord_ListsTheTrueStartLines()
    {
        // Act
        var report = await new CsvFormat(new CsvFormatOptions()).ImportAsync(
            TestInput.Utf8(Input),
            s_map,
            new CsvImportOptions
            {
                Strategy = ImportStrategy.Partial,
                Binding = ColumnBinding.ByHeaderName,
                IncludeItemLocations = true,
            },
            Token);

        // Assert
        Assert.Equal(1, report.RowsRejected);
        Assert.Equal([new Article("A", 1), new Article("B\nb", 2), new Article("D", 4)], report.Items);
        Assert.Equal(
            [(1L, 2L), (2L, 4L), (4L, 7L)],
            report.ItemLocations!.Select(location => (location.RecordNumber, location.RowNumber)));

        Assert.All(report.ItemLocations!.Zip(report.Items!), pair => Assert.Same(pair.Second, pair.First.Item));
    }

    [Fact]
    public async Task ImportAsync_StrictWithTheSameRejectedRecord_ReleasesNoLocation()
    {
        // Act
        var report = await new CsvFormat(new CsvFormatOptions()).ImportAsync(
            TestInput.Utf8(Input),
            s_map,
            new CsvImportOptions
            {
                Strategy = ImportStrategy.Strict,
                Binding = ColumnBinding.ByHeaderName,
                IncludeItemLocations = true,
            },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Empty(report.Items!);
        Assert.Empty(report.ItemLocations!);
    }

    [Theory]
    [InlineData(true, null, true)]
    [InlineData(null, true, true)]
    [InlineData(false, true, false)]
    [InlineData(null, null, false)]
    public async Task ImportAsync_ItemLocationsPerCallOrFormatDefault_CallValueWins(
        bool? call,
        bool? formatDefault,
        bool listed
    )
    {
        // Arrange
        var format = new CsvFormat(
            new CsvFormatOptions { Import = new CsvImportOptions { IncludeItemLocations = formatDefault } });

        // Act
        var report = await format.ImportAsync(
            TestInput.Utf8("A,1\nB,2"),
            s_map,
            new CsvImportOptions { IncludeItemLocations = call },
            Token);

        // Assert
        Assert.Equal(2, report.Items!.Count);
        Assert.Equal(listed, report.ItemLocations is not null);
    }

    [Fact]
    public async Task ImportAsync_LocatedBatchDestinationWithTheSameInput_PassesTheTrueStartLinesToTheWriter()
    {
        // Arrange
        List<TabularItemLocation<Article>> written = [];
        var destination = TabularBatchDestination.ForLocated<Article>(
            (batch, _) =>
            {
                written.AddRange(batch);

                return Task.CompletedTask;
            },
            new TabularBatchOptions { BatchSize = 2 });

        // Act
        var report = await new CsvFormat(new CsvFormatOptions()).ImportAsync(
            TestInput.Utf8(Input),
            s_map,
            destination,
            new CsvImportOptions
            {
                Strategy = ImportStrategy.Partial,
                Binding = ColumnBinding.ByHeaderName,
            },
            Token);

        // Assert
        Assert.Equal((3L, 1L), (report.RowsImported, report.RowsRejected));
        Assert.Equal(
            [(new Article("A", 1), 1L, 2L), (new Article("B\nb", 2), 2L, 4L), (new Article("D", 4), 4L, 7L)],
            written.Select(location => (location.Item, location.RecordNumber, location.RowNumber)));
    }

    private sealed record Article(
        string Number,
        int Stock
    );
}
