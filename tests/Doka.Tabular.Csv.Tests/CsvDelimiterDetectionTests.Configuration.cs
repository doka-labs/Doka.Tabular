namespace Doka.Tabular.Csv.Tests;

/// <summary>
/// The rules of the candidates: they exclude a fixed delimiter in the same options, a call replaces the choice of the
/// format instance, and invalid candidates are configuration errors before reading.
/// </summary>
public sealed partial class CsvDelimiterDetectionTests
{
    [Fact]
    public async Task ImportAsync_CandidatesAndDelimiterInTheCall_IsAConfigurationErrorBeforeReading()
    {
        // Act
        var report = await s_format.ImportAsync(
            TestInput.Utf8("a;1"),
            s_map,
            new CsvImportOptions
            {
                Delimiter = ';',
                DelimiterCandidates = s_candidates,
            },
            Token);

        // Assert
        AssertConfigurationError(report, "exclude each other");
    }

    [Fact]
    public async Task ImportAsync_CandidatesAndDelimiterInTheFormatDefaults_IsAConfigurationErrorBeforeReading()
    {
        // Arrange
        var format = new CsvFormat(
            new CsvFormatOptions
            {
                Import = new CsvImportOptions
                {
                    Delimiter = ';',
                    DelimiterCandidates = s_candidates,
                },
            });

        // Act
        var report = await format.ImportAsync(TestInput.Utf8("a;1"), s_map, Token);

        // Assert
        AssertConfigurationError(report, "exclude each other");
    }

    [Fact]
    public async Task ImportAsync_CandidatesPerCallOverADefaultDelimiter_DetectTheDelimiter()
    {
        // Arrange
        var format = new CsvFormat(new CsvFormatOptions { Import = new CsvImportOptions { Delimiter = '|' } });

        // Act
        var report = await format.ImportAsync(TestInput.Utf8("a;1"), s_map, Candidates(s_candidates), Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Pair("a", "1")], report.Items);
        Assert.Equal(';', report.CsvDelimiter);
    }

    [Fact]
    public async Task ImportAsync_DelimiterPerCallOverDefaultCandidates_UsesTheDelimiter()
    {
        // Arrange
        var format = new CsvFormat(
            new CsvFormatOptions { Import = new CsvImportOptions { DelimiterCandidates = s_candidates } });

        // Act
        var report = await format.ImportAsync(
            TestInput.Utf8("a;b|1"),
            s_map,
            new CsvImportOptions { Delimiter = '|' },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Pair("a;b", "1")], report.Items);
        Assert.Equal('|', report.CsvDelimiter);
    }

    [Fact]
    public async Task ImportAsync_DefaultCandidatesWithoutDialectPerCall_DetectTheDelimiter()
    {
        // Arrange
        var format = new CsvFormat(
            new CsvFormatOptions { Import = new CsvImportOptions { DelimiterCandidates = s_candidates } });

        // Act
        var report = await format.ImportAsync(
            TestInput.Utf8("a\t1"),
            s_map,
            new CsvImportOptions { Strategy = ImportStrategy.Strict },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Pair("a", "1")], report.Items);
        Assert.Equal('\t', report.CsvDelimiter);
    }

    [Theory]
    [InlineData('"')]
    [InlineData('\r')]
    [InlineData('\n')]
    public async Task ImportAsync_CandidateThatStructuresRecords_IsAConfigurationErrorBeforeReading(
        char candidate
    )
    {
        // Act
        var report = await s_format.ImportAsync(TestInput.Utf8("a;1"), s_map, Candidates([';', candidate]), Token);

        // Assert
        AssertConfigurationError(report, "quote, carriage return, or line feed");
    }

    [Fact]
    public async Task ImportAsync_RepeatedCandidate_IsAConfigurationErrorBeforeReading()
    {
        // Act
        var report = await s_format.ImportAsync(TestInput.Utf8("a;1"), s_map, Candidates([';', ',', ';']), Token);

        // Assert
        AssertConfigurationError(report, "distinct");
    }

    [Fact]
    public async Task ImportAsync_EmptyCandidates_IsAConfigurationErrorBeforeReading()
    {
        // Act
        var report = await s_format.ImportAsync(TestInput.Utf8("a;1"), s_map, Candidates([]), Token);

        // Assert
        AssertConfigurationError(report, "at least one");
    }

    private static void AssertConfigurationError<T>(
        ImportReport<T> report,
        string message
    )
    {
        Assert.Equal(ReportStatus.Failed, report.Status);
        var error = Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Configuration.Invalid, error.Code);
        Assert.Contains(message, error.Message, StringComparison.Ordinal);
        Assert.Equal(0, report.RowsRead);
        Assert.Null(report.CsvDelimiter);
    }
}
