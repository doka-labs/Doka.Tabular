namespace Doka.Tabular.Csv.Tests;

/// <summary>
/// Detection over the prepared input: forward-only and offset streams are read once into the import buffer, the
/// limits of the call apply, and errors that do not depend on the delimiter are reported by the read itself.
/// </summary>
public sealed partial class CsvDelimiterDetectionTests
{
    [Fact]
    public async Task ImportAsync_ForwardOnlyStream_DetectsTheDelimiterAndReadsEveryRecord()
    {
        // Arrange
        var forward = new ForwardOnlyStream(TestInput.Utf8("a;1\nb;2"));

        // Act
        var report = await s_format.ImportAsync(forward, s_map, Candidates(s_candidates), Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Pair("a", "1"), new Pair("b", "2")], report.Items);
        Assert.Equal(';', report.CsvDelimiter);
        Assert.False(forward.Disposed);
    }

    [Fact]
    public async Task ImportAsync_ForwardOnlyStreamBeyondTheImportBufferWithoutSpill_IsALimitError()
    {
        // Arrange
        var format = new CsvFormat(
            new CsvFormatOptions
            {
                ImportBufferBytes = 4,
                AllowSpill = false,
            });

        // Act
        var report = await format.ImportAsync(
            new ForwardOnlyStream(TestInput.Utf8("a;1\nb;2")),
            s_map,
            Candidates(s_candidates),
            Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Resource.LimitExceeded),
            (report.Status, report.FatalError?.Code));

        Assert.Equal(0, report.RowsRead);
    }

    [Fact]
    public async Task ImportAsync_SeekableStreamBeyondTheImportBufferWithoutSpill_IsReadInPlace()
    {
        // Arrange
        var format = new CsvFormat(
            new CsvFormatOptions
            {
                ImportBufferBytes = 4,
                AllowSpill = false,
            });

        // Act
        var report = await format.ImportAsync(TestInput.Utf8("a;1\nb;2"), s_map, Candidates(s_candidates), Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Pair("a", "1"), new Pair("b", "2")], report.Items);
    }

    [Fact]
    public async Task ImportAsync_SeekableStreamAfterItsStart_IsReadFromItsPosition()
    {
        // Arrange
        var input = TestInput.Utf8("x,y\na;1");
        input.Position = 4;

        // Act
        var report = await s_format.ImportAsync(input, s_map, Candidates([',', ';']), Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Pair("a", "1")], report.Items);
        Assert.Equal(';', report.CsvDelimiter);
    }

    [Theory]
    [InlineData(7, true)]
    [InlineData(6, false)]
    public async Task ImportAsync_MaxInputBytesWithCandidates_AppliesToTheBufferedInput(
        long maximum,
        bool succeeds
    )
    {
        // Arrange
        var format = new CsvFormat(new CsvFormatOptions { MaxInputBytes = maximum });

        // Act
        var report = await format.ImportAsync(
            new ForwardOnlyStream(TestInput.Utf8("a;1\nb;2")),
            s_map,
            Candidates(s_candidates),
            Token);

        // Assert
        Assert.Equal(
            succeeds
                ? (ReportStatus.Succeeded, null)
                : (ReportStatus.Failed, TabularErrorCodes.Resource.LimitExceeded),
            (report.Status, report.FatalError?.Code));
    }

    [Fact]
    public async Task ImportAsync_CandidateThatJoinsFieldsBeyondMaxFieldCharacters_IsRuledOut()
    {
        // Arrange
        var format = new CsvFormat(new CsvFormatOptions { MaxFieldCharacters = 3 });

        // Act
        var report = await format.ImportAsync(TestInput.Utf8("ab;cd\nef;gh"), s_map, Candidates([',', ';']), Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Pair("ab", "cd"), new Pair("ef", "gh")], report.Items);
        Assert.Equal(';', report.CsvDelimiter);
    }

    [Fact]
    public async Task ImportAsync_EveryCandidateBeyondMaxFieldCharacters_IsALimitError()
    {
        // Arrange
        var format = new CsvFormat(new CsvFormatOptions { MaxFieldCharacters = 3 });

        // Act
        var report = await format.ImportAsync(TestInput.Utf8("ab;cd\nef;gh"), s_map, Candidates([',', '|']), Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Resource.LimitExceeded),
            (report.Status, report.FatalError?.Code));

        Assert.Null(report.CsvDelimiter);
    }

    [Fact]
    public async Task ImportAsync_InvalidBytesWithCandidates_AreAnEncodingErrorAndNotADelimiterError()
    {
        // Arrange
        var input = TestInput.Bytes([.. "a;1\nb;"u8, 0xFF]);

        // Act
        var report = await s_format.ImportAsync(input, s_map, Candidates(s_candidates), Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Parsing.InvalidEncoding),
            (report.Status, report.FatalError?.Code));

        Assert.Equal(';', report.CsvDelimiter);
    }

    [Fact]
    public async Task ImportAsync_ByteOrderMarkBeforeTheHeader_IsRemovedForDetectionAndHeaders()
    {
        // Arrange
        var input = TestInput.Bytes([0xEF, 0xBB, 0xBF, .. "first;second\na;b"u8]);

        // Act
        var report = await s_format.ImportAsync(
            input,
            s_headerMap,
            new CsvImportOptions
            {
                DelimiterCandidates = s_candidates,
                Binding = ColumnBinding.ByHeaderName,
            },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Pair("a", "b")], report.Items);
        Assert.Equal(';', report.CsvDelimiter);
    }

    [Fact]
    public async Task ImportAsync_BrokenRecordAmongTheInspected_IsASyntaxErrorOfThatRecord()
    {
        // Arrange
        var options = new CsvImportOptions
        {
            DelimiterCandidates = s_candidates,
            Strategy = ImportStrategy.Partial,
        };

        // Act
        var report = await s_format.ImportAsync(TestInput.Utf8("a;1\nb\"x;2\nc;3"), s_map, options, Token);

        // Assert
        Assert.Equal([new Pair("a", "1"), new Pair("c", "3")], report.Items);
        var error = Assert.Single(report.Errors);
        Assert.Equal((TabularErrorCodes.Parsing.InvalidSyntax, 2L), (error.Code, error.Location.RowNumber));

        Assert.Equal(';', report.CsvDelimiter);
    }
}
