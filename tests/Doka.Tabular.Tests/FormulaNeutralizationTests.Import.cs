using FsCheck.Xunit;

namespace Doka.Tabular.Tests;

/// <summary>
/// The import removes exactly the quote that the export put before a formula start, headers included, so export and
/// import round-trip exactly; without the option, and before other text, the quote stays part of the value.
/// </summary>
public sealed partial class FormulaNeutralizationTests
{
    [Theory]
    [MemberData(nameof(PrefixedFormulaStarts))]
    public async Task ImportAsync_PrefixedFormulaStart_RemovesTheQuote(
        string value,
        string written
    )
    {
        // Act
        var report = await s_csv.ImportAsync(TestInput.Utf8(written), s_notes, s_removing, Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(
            value,
            Assert.Single(report.Items!)
                .Text);
    }

    [Fact]
    public async Task ImportAsync_PrefixedFormulaStartWithoutTheOption_KeepsTheQuote()
    {
        // Act
        var report = await s_csv.ImportAsync(TestInput.Utf8("'=1"), s_notes, new CsvImportOptions(), Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(
            "'=1",
            Assert.Single(report.Items!)
                .Text);
    }

    [Theory]
    [InlineData("'a")]
    [InlineData("'5")]
    [InlineData("' =1")]
    [InlineData("'")]
    public async Task ImportAsync_QuoteBeforeOtherText_KeepsTheQuote(
        string field
    )
    {
        // Act
        var report = await s_csv.ImportAsync(TestInput.Utf8(field), s_notes, s_removing, Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(
            field,
            Assert.Single(report.Items!)
                .Text);
    }

    [Fact]
    public async Task ImportAsync_SeveralQuotesBeforeAFormulaStart_RemovesExactlyOne()
    {
        // Act
        var report = await s_csv.ImportAsync(TestInput.Utf8("'''-1"), s_notes, s_removing, Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(
            "''-1",
            Assert.Single(report.Items!)
                .Text);
    }

    [Fact]
    public async Task ImportAsync_PrefixedHeaderBoundByName_FindsTheColumn()
    {
        // Act
        var report = await s_csv.ImportAsync(
            TestInput.Utf8("'=Total\r\na"),
            HeaderMap(),
            s_removing with { Binding = ColumnBinding.ByHeaderName },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(
            "a",
            Assert.Single(report.Items!)
                .Text);
    }

    [Fact]
    public async Task ImportAsync_PrefixedHeaderBoundByNameWithoutTheOption_ReportsTheMissingColumn()
    {
        // Act
        var report = await s_csv.ImportAsync(
            TestInput.Utf8("'=Total\r\na"),
            HeaderMap(),
            new CsvImportOptions { Binding = ColumnBinding.ByHeaderName },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Contains(report.Errors, error => error.Code == TabularErrorCodes.Schema.MissingColumn);
        Assert.Equal(0, report.RowsImported);
    }

    [Theory]
    [InlineData("=1")]
    [InlineData("'=1")]
    [InlineData("''-x")]
    [InlineData("'")]
    [InlineData("'a")]
    [InlineData("-5")]
    [InlineData("\uFF20x")]
    [InlineData("\r\n=x")]
    [InlineData("\t")]
    [InlineData("=a,\"b\"")]
    public async Task ExportThenImport_FreeTextWithTheOption_RoundTripsExactly(
        string value
    )
    {
        // Act
        var (exported, text) = await ExportAsync([new Note(value)], s_notes, s_neutralizing);
        var imported = await s_csv.ImportAsync(TestInput.Utf8(text), s_notes, s_removing, Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, exported.Status);
        Assert.Equal(ReportStatus.Succeeded, imported.Status);
        Assert.Equal(
            value,
            Assert.Single(imported.Items!)
                .Text);
    }

    [Fact]
    public async Task ExportThenImport_NullTextOfANumberFieldWithTheOption_ReadsNull()
    {
        // Arrange
        var map = TabularMap
            .For<Optional>()
            .Column(x => x.Count, index: 0, configure: c => c.NullText("-"))
            .Build();

        // Act
        var (exported, text) = await ExportAsync([new Optional(null), new Optional(-1)], map, s_neutralizing);
        var imported = await s_csv.ImportAsync(TestInput.Utf8(text), map, s_removing, Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, exported.Status);
        Assert.Equal(ReportStatus.Succeeded, imported.Status);
        Assert.Equal([null, -1], imported.Items!.Select(item => item.Count));
    }

    [Property(MaxTest = 2_000)]
    public void HasPrefix_PrefixedTextOfTheExport_IsRecognizedExactlyWhenTheExportAddedIt(
        byte[] choices
    )
    {
        // Arrange
        const string alphabet = "'=+-@\t\r\na 5\uFF1D\uFF0B\uFF0D\uFF20";
        var value = new string([.. choices.Select(choice => alphabet[choice % alphabet.Length])]);

        // Act
        var prefixed = FormulaNeutralization.NeedsPrefix(value);
        var written = prefixed
            ? FormulaNeutralization.Prefix + value
            : value;

        var removed = FormulaNeutralization.HasPrefix(written);

        // Assert
        // WHY: The import removes a quote exactly when the export added one, so the round trip is exact.
        Assert.True(prefixed == removed, $"'{value}': prefixed {prefixed}, removed {removed}");
    }
}
