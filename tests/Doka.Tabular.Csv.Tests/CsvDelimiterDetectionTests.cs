namespace Doka.Tabular.Csv.Tests;

/// <summary>
/// Delimiter detection from candidates: the one candidate that splits every inspected record into the same number
/// of fields is used, a file without any candidate takes the first one, and several or no fitting candidates end
/// the import before the first record.
/// </summary>
public sealed partial class CsvDelimiterDetectionTests
{
    private static readonly CsvFormat s_format = new(new CsvFormatOptions());

    private static readonly char[] s_candidates = [';', ',', '\t'];

    private static readonly TabularMap<Pair> s_map = TabularMap
        .For<Pair>()
        .Column(x => x.First, index: 0)
        .Column(x => x.Second, index: 1)
        .Build();

    private static readonly TabularMap<Pair> s_headerMap = TabularMap
        .For<Pair>()
        .Column(x => x.First, index: 0, configure: c => c.Header("first"))
        .Column(x => x.Second, index: 1, configure: c => c.Header("second"))
        .Build();

    private static readonly TabularMap<Line> s_lineMap = TabularMap
        .For<Line>()
        .Column(x => x.Text, index: 0)
        .Build();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(';')]
    [InlineData(',')]
    [InlineData('\t')]
    public async Task ImportAsync_FileWithOneFittingCandidate_ReadsTheRecordsWithIt(
        char delimiter
    )
    {
        // Arrange
        var text = $"a{delimiter}1\nb{delimiter}2";

        // Act
        var report = await s_format.ImportAsync(TestInput.Utf8(text), s_map, Candidates(s_candidates), Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Pair("a", "1"), new Pair("b", "2")], report.Items);
        Assert.Equal(delimiter, report.CsvDelimiter);
    }

    [Fact]
    public async Task ImportAsync_SingleColumnFileWithoutAnyCandidate_UsesTheFirstCandidate()
    {
        // Act
        var report = await s_format.ImportAsync(TestInput.Utf8("a\nb"), s_lineMap, Candidates(['|', ';']), Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Line("a"), new Line("b")], report.Items);
        Assert.Equal('|', report.CsvDelimiter);
    }

    [Fact]
    public async Task ImportAsync_EmptyFile_UsesTheFirstCandidate()
    {
        // Act
        var report = await s_format.ImportAsync(TestInput.Utf8(string.Empty), s_lineMap, Candidates(['|', ';']), Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(0, report.RowsRead);
        Assert.Equal('|', report.CsvDelimiter);
    }

    [Fact]
    public async Task ImportAsync_TwoCandidatesFitEveryRecord_IsAFormatMismatchNamingThemWithoutRecords()
    {
        // Act
        var report = await s_format.ImportAsync(TestInput.Utf8("a;b,c\nd;e,f"), s_map, Candidates(s_candidates), Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        var error = Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Schema.FormatMismatch, error.Code);
        Assert.Contains("';', ','", error.Message, StringComparison.Ordinal);
        Assert.Equal(0, report.RowsRead);
        Assert.Empty(report.Items!);
        Assert.Null(report.CsvDelimiter);
    }

    [Fact]
    public async Task ImportAsync_CandidateInsideQuotesOnly_DoesNotCountForThatCandidate()
    {
        // Arrange
        var text = "\"x;y\",b\n\"c;d\",e";

        // Act
        var report = await s_format.ImportAsync(TestInput.Utf8(text), s_map, Candidates(s_candidates), Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Pair("x;y", "b"), new Pair("c;d", "e")], report.Items);
        Assert.Equal(',', report.CsvDelimiter);
    }

    [Fact]
    public async Task ImportAsync_CandidateWithDifferentFieldCounts_IsNotChosenOverAConsistentOne()
    {
        // Arrange
        var text = "a;b,c\nd;e,f;g";

        // Act
        var report = await s_format.ImportAsync(TestInput.Utf8(text), s_map, Candidates(s_candidates), Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Pair("a;b", "c"), new Pair("d;e", "f;g")], report.Items);
        Assert.Equal(',', report.CsvDelimiter);
    }

    [Fact]
    public async Task ImportAsync_OnlyCandidateWithDifferentFieldCounts_IsAFormatMismatchNamingTheCandidates()
    {
        // Act
        var report = await s_format.ImportAsync(TestInput.Utf8("a;b\nc;d;e"), s_map, Candidates(s_candidates), Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        var error = Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Schema.FormatMismatch, error.Code);
        Assert.Contains("';', ',', U+0009", error.Message, StringComparison.Ordinal);
        Assert.Equal(0, report.RowsRead);
        Assert.Null(report.CsvDelimiter);
    }

    [Theory]
    [InlineData(ColumnBinding.ByHeaderName)]
    [InlineData(ColumnBinding.ByIndexWithHeader)]
    public async Task ImportAsync_WithHeader_OnlyTheHeaderRecordDecides(
        ColumnBinding binding
    )
    {
        // Arrange
        var text = "first;second\na;b,c;d\ne;f";
        var map = binding == ColumnBinding.ByHeaderName
            ? s_headerMap
            : s_map;

        // Act
        var report = await s_format.ImportAsync(
            TestInput.Utf8(text),
            map,
            new CsvImportOptions
            {
                DelimiterCandidates = s_candidates,
                Binding = binding,
            },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Pair("a", "b,c"), new Pair("e", "f")], report.Items);
        Assert.Equal(';', report.CsvDelimiter);
    }

    [Fact]
    public async Task ImportAsync_HeaderWithTwoFittingCandidates_IsAFormatMismatch()
    {
        // Act
        var report = await s_format.ImportAsync(
            TestInput.Utf8("first;x,second\na;b"),
            s_headerMap,
            new CsvImportOptions
            {
                DelimiterCandidates = s_candidates,
                Binding = ColumnBinding.ByHeaderName,
            },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Equal(
            TabularErrorCodes.Schema.FormatMismatch,
            Assert.Single(report.Errors)
                .Code);

        Assert.Null(report.CsvDelimiter);
    }

    [Fact]
    public async Task ImportAsync_WithoutHeaderAndADifferentRecordAfterTheInspectedOnes_UsesTheDetectedDelimiter()
    {
        // Arrange
        var text = string.Concat(Enumerable.Repeat("a;b\n", 20)) + "c;d;e\n";

        // Act
        var report = await s_format.ImportAsync(TestInput.Utf8(text), s_map, Candidates(s_candidates), Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(21, report.Items!.Count);
        Assert.Equal(new Pair("c", "d"), report.Items[20]);
        Assert.Equal(';', report.CsvDelimiter);
    }

    [Fact]
    public async Task ImportAsync_WithoutHeaderAndADifferentLastInspectedRecord_IsAFormatMismatch()
    {
        // Arrange
        var text = string.Concat(Enumerable.Repeat("a;b\n", 19)) + "c;d;e\n";

        // Act
        var report = await s_format.ImportAsync(TestInput.Utf8(text), s_map, Candidates(s_candidates), Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Equal(
            TabularErrorCodes.Schema.FormatMismatch,
            Assert.Single(report.Errors)
                .Code);

        Assert.Equal(0, report.RowsRead);
    }

    [Fact]
    public async Task ImportAsync_FixedDelimiter_IsReportedAsUsedDelimiter()
    {
        // Act
        var report = await s_format.ImportAsync(
            TestInput.Utf8("a|1"),
            s_map,
            new CsvImportOptions { Delimiter = '|' },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Pair("a", "1")], report.Items);
        Assert.Equal('|', report.CsvDelimiter);
    }

    [Fact]
    public async Task ImportAsync_NeitherDelimiterNorCandidates_ReportsTheComma()
    {
        // Act
        var report = await s_format.ImportAsync(TestInput.Utf8("a,1"), s_map, Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(',', report.CsvDelimiter);
    }

    private static CsvImportOptions Candidates(
        char[] candidates
    ) => new() { DelimiterCandidates = candidates };

    private sealed record Pair(
        string First,
        string Second
    );

    private sealed record Line(string Text);
}
