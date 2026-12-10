namespace Doka.Tabular.Csv.Tests;

/// <summary>
/// Line breaks that do not separate records: a carriage return without line feed, a single line feed where CRLF is
/// required, and the line breaks that end a rejected record.
/// </summary>
public sealed class CsvRecordBoundaryTests
{
    private static readonly TabularMap<Entry> s_map = TabularMap
        .For<Entry>()
        .Column(x => x.Text, index: 0)
        .Column(x => x.Number, index: 1)
        .Build();

    private static readonly CsvFormat s_format = new(new CsvFormatOptions());

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("a,1\rb,2")]
    [InlineData("a,\"1\"\rb,2")]
    public async Task ImportAsync_CarriageReturnWithoutLineFeedAfterAField_IsASyntaxErrorOfThatRecord(
        string csv
    )
    {
        // Act
        var report = await s_format.ImportAsync(TestInput.Utf8(csv), s_map, Partial(), Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(
            (TabularErrorCodes.Parsing.InvalidSyntax, 1L, 1L),
            (error.Code, error.Location.RowNumber!.Value, error.Location.RecordNumber!.Value));

        Assert.Contains("carriage return", error.Message, StringComparison.Ordinal);
        Assert.Equal([new Entry("b", 2)], report.Items);
    }

    [Fact]
    public async Task ImportAsync_CarriageReturnAndLineFeedAfterAField_SeparatesTheRecords()
    {
        // Act
        var report = await s_format.ImportAsync(TestInput.Utf8("a,1\r\nb,2"), s_map, Partial(), Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Entry("a", 1), new Entry("b", 2)], report.Items);
    }

    [Fact]
    public async Task ImportAsync_EmptyLineOfACarriageReturnWithoutLineFeed_IsASyntaxErrorOfItsLine()
    {
        // Act
        var report = await s_format.ImportAsync(TestInput.Utf8("a,1\n\rb,2"), s_map, Partial(), Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal((TabularErrorCodes.Parsing.InvalidSyntax, 2L), (error.Code, error.Location.RowNumber!.Value));

        Assert.Contains("carriage return", error.Message, StringComparison.Ordinal);
        Assert.Equal([new Entry("a", 1), new Entry("b", 2)], report.Items);
    }

    [Fact]
    public async Task ImportAsync_EmptyLineOfASingleLineFeedWithCrLfRequired_IsASyntaxErrorOfItsLine()
    {
        // Act
        var report = await s_format.ImportAsync(
            TestInput.Utf8("a,1\r\n\nb,2"),
            s_map,
            Partial() with { RequireCrLf = true },
            Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal((TabularErrorCodes.Parsing.InvalidSyntax, 2L), (error.Code, error.Location.RowNumber!.Value));

        Assert.Contains("single line feed", error.Message, StringComparison.Ordinal);
        Assert.Equal([new Entry("a", 1), new Entry("b", 2)], report.Items);
    }

    [Fact]
    public async Task ImportAsync_EmptyLineOfACarriageReturnAndLineFeedWithCrLfRequired_IsSkipped()
    {
        // Act
        var report = await s_format.ImportAsync(
            TestInput.Utf8("a,1\r\n\r\nb,2"),
            s_map,
            Partial() with { RequireCrLf = true },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Entry("a", 1), new Entry("b", 2)], report.Items);
    }

    [Theory]
    [InlineData("a\"b,1\r\nc,x")]
    [InlineData("a\"b,1\rc,x")]
    [InlineData("a\"b,1\nc,x")]
    public async Task ImportAsync_LineAfterAQuoteInAnUnquotedField_StartsOnTheNextPhysicalLine(
        string csv
    )
    {
        // Act
        var report = await s_format.ImportAsync(TestInput.Utf8(csv), s_map, Partial(), Token);

        // Assert
        Assert.Equal(
            [(TabularErrorCodes.Parsing.InvalidSyntax, 1L), (TabularErrorCodes.Conversion.InvalidFormat, 2L)],
            report.Errors.Select(error => (error.Code, error.Location.RowNumber!.Value)));
    }

    [Fact]
    public async Task ImportAsync_QuotedCarriageReturnAndLineFeedWithoutLineBreaksInFields_EndsTheRejectedLineOnce()
    {
        // Act
        var report = await s_format.ImportAsync(
            TestInput.Utf8("\"a\r\nb,x"),
            s_map,
            Partial() with { AllowLineBreaksInFields = false },
            Token);

        // Assert
        Assert.Equal(
            [(TabularErrorCodes.Parsing.InvalidSyntax, 1L), (TabularErrorCodes.Conversion.InvalidFormat, 2L)],
            report.Errors.Select(error => (error.Code, error.Location.RowNumber!.Value)));
    }

    [Fact]
    public async Task ImportAsync_QuoteNotClosedBeforeTheEndWithoutLineBreaksInFields_RejectsOnlyTheLastRecord()
    {
        // Act
        var report = await s_format.ImportAsync(
            TestInput.Utf8("a,1\n\"b,2"),
            s_map,
            Partial() with { AllowLineBreaksInFields = false },
            Token);

        // Assert
        Assert.Equal(ReportStatus.CompletedWithErrors, report.Status);
        Assert.Null(report.FatalError);
        var error = Assert.Single(report.Errors);
        Assert.Equal(
            (TabularErrorCodes.Parsing.InvalidSyntax, 2L, 0),
            (error.Code, error.Location.RowNumber!.Value, error.Location.ColumnIndex!.Value));

        Assert.Equal([new Entry("a", 1)], report.Items);
    }

    [Fact]
    public async Task ImportAsync_QuoteNotClosedBeforeTheEndWithLineBreaksInFields_AbortsTheImport()
    {
        // Act
        var report = await s_format.ImportAsync(TestInput.Utf8("a,1\n\"b,2"), s_map, Partial(), Token);

        // Assert
        Assert.Equal((ReportStatus.Failed, false), (report.Status, report.IsComplete));
        Assert.Equal(
            (TabularErrorCodes.Parsing.InvalidSyntax, 2L),
            (report.FatalError?.Code, report.FatalError!.Location.RowNumber!.Value));

        Assert.Equal(report.FatalError, Assert.Single(report.Errors));
        Assert.Equal([new Entry("a", 1)], report.Items);
    }

    private static CsvImportOptions Partial() => new() { Strategy = ImportStrategy.Partial };

    private sealed record Entry(
        string Text,
        int Number
    );
}
