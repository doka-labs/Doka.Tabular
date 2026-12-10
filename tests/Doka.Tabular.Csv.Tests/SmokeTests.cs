namespace Doka.Tabular.Csv.Tests;

public sealed class SmokeTests
{
    private static readonly TabularMap<Article> s_map = TabularMap
        .For<Article>()
        .Column(x => x.Number, index: 0)
        .Column(x => x.Stock, index: 1)
        .Build();

    private static CsvFormat Format() => new(new CsvFormatOptions());

    private static MemoryStream Utf8(
        string text
    ) => new(Encoding.UTF8.GetBytes(text));

    [Fact]
    public async Task ImportAsync_PartialWithInvalidStock_ReturnsValidRowsAndOneError()
    {
        // Act
        var report = await Format()
            .ImportAsync(
                Utf8("A-01,12\nA-02,unbekannt\nA-03,0"),
                s_map,
                new CsvImportOptions { Strategy = ImportStrategy.Partial },
                TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(ReportStatus.CompletedWithErrors, report.Status);
        Assert.Equal([new Article("A-01", 12), new Article("A-03", 0)], report.Items);
        var error = Assert.Single(report.Errors);
        Assert.Equal(2, error.Location.RecordNumber);
        Assert.Equal(1, error.Location.ColumnIndex);
        Assert.Equal("Stock", error.Location.PropertyPath?.Value);
    }

    [Fact]
    public async Task ImportAsync_StrictWithInvalidStock_ReturnsNoRows()
    {
        // Act
        var report = await Format()
            .ImportAsync(Utf8("A-01,12\nA-02,unbekannt\nA-03,0"), s_map, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.True(report.IsComplete);
        Assert.Empty(report.Items!);
        Assert.Equal(1, report.RowsRejected);
        Assert.Empty(report.RejectedRecordLocations);
    }

    [Theory]
    [InlineData(0, ImportStrategy.Strict)]
    [InlineData(1, ImportStrategy.Strict)]
    [InlineData(0, ImportStrategy.Partial)]
    [InlineData(1, ImportStrategy.Partial)]
    public async Task ImportAsync_RejectedRecordLocationsRequested_ListsEveryRejectionRegardlessOfDetailBudget(
        int limit,
        ImportStrategy strategy
    )
    {
        // Arrange
        var csv = new CsvFormat(
            new CsvFormatOptions
            {
                Import = new CsvImportOptions { IncludeRejectedRecordLocations = true },
            });

        using var input = Utf8("\"two\nlines\",1\ninvalid,x\ndup,3\ndup,4\na\"b,5");

        // Act
        var report = await csv.ImportAsync(
            input,
            s_map,
            new CsvImportOptions
            {
                SourceKey = s_map.Key(row => row.Number),
                Strategy = strategy,
                MaxErrorDetails = limit,
            },
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(4, report.RowsRejected);
        Assert.Equal(4 - limit, report.OmittedErrorCount);
        Assert.Equal(limit, report.Errors.Count);
        Assert.Equal(
            new[] { (2L, 3), (3L, 4), (4L, 5), (5L, (long?)6) },
            report
                .RejectedRecordLocations
                .OrderBy(row => row.RecordNumber)
                .Select(row => (row.RecordNumber, row.RowNumber)));

        Assert.Equal(
            strategy == ImportStrategy.Strict
                ? 0
                : 1,
            report.Items!.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ImportAsync_RejectedRecordLocationsPerCall_UseRecordStartAndKeepFatalErrorSeparate(
        bool capture
    )
    {
        // Arrange
        var csv = new CsvFormat(
            new CsvFormatOptions
            {
                Import = new CsvImportOptions { IncludeRejectedRecordLocations = !capture },
            });

        using var input = Utf8("\"bad\nconversion\",x\n\"bad\nsyntax\",x\"y\n\"unterminated");

        // Act
        var report = await csv.ImportAsync(
            input,
            s_map,
            new CsvImportOptions
            {
                IncludeRejectedRecordLocations = capture,
                Strategy = ImportStrategy.Partial,
            },
            TestContext.Current.CancellationToken);

        // Assert
        Assert.False(report.IsComplete);
        Assert.Equal(2, report.RowsRejected);
        Assert.Equal(5, report.FatalError!.Location.RowNumber);
        Assert.Equal(new long?[] { 2, 4, 5 }, report.Errors.Select(error => error.Location.RowNumber));
        Assert.Equal(
            capture
                ? new long?[] { 1, 3 }
                : [],
            report.RejectedRecordLocations.Select(row => row.RowNumber));

        Assert.Equal(
            capture
                ? new long[] { 1, 2 }
                : [],
            report.RejectedRecordLocations.Select(row => row.RecordNumber));
    }

    [Fact]
    public async Task ExportAsync_TwoRows_WritesCrLfSeparatedRecords()
    {
        // Act
        var (report, file) = await Format()
            .ExportAsync(
                new[] { new Article("A-01", 12), new Article("A-03", 0) },
                s_map,
                TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.NotNull(file);
        await using (file)
        {
            using var reader = new StreamReader(file);
            Assert.Equal("A-01,12\r\nA-03,0", await reader.ReadToEndAsync(TestContext.Current.CancellationToken));
        }
    }

    private sealed record Article(
        string Number,
        int Stock
    );
}
