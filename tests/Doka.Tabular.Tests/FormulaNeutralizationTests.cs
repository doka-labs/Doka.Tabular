namespace Doka.Tabular.Tests;

/// <summary>
/// The single-quote prefix against formula injection in CSV: with the option, free text that starts like a formula
/// gets one quote on export, and the import removes exactly that quote again; formatted values such as numbers and
/// Excel cells stay unchanged.
/// </summary>
public sealed partial class FormulaNeutralizationTests
{
    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    public enum Direction
    {
        Down = -1,
        Up = 1,
    }

    private static readonly CsvFormat s_csv = new(new CsvFormatOptions());

    private static readonly CsvExportOptions s_neutralizing = new() { NeutralizeFormulas = true };

    private static readonly CsvImportOptions s_removing = new() { NeutralizeFormulas = true };

    private static readonly TabularMap<Note> s_notes = TabularMap
        .For<Note>()
        .Column(x => x.Text, index: 0)
        .Build();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Every formula start with its value and the CSV field the export writes with the option.</summary>
    public static TheoryData<string, string> PrefixedFormulaStarts => new()
    {
        { "=1+1", "'=1+1" },
        { "+1", "'+1" },
        { "-1", "'-1" },
        { "@SUM(A1)", "'@SUM(A1)" },
        { "\tx", "'\tx" },
        { "\rx", "\"'\rx\"" },
        { "\nx", "\"'\nx\"" },
        { "\uFF1D1", "'\uFF1D1" },
        { "\uFF0B1", "'\uFF0B1" },
        { "\uFF0D1", "'\uFF0D1" },
        { "\uFF20x", "'\uFF20x" },
    };

    /// <summary>Every formula start with its value and the CSV field the export writes without the option.</summary>
    public static TheoryData<string, string> UnchangedFormulaStarts => new()
    {
        { "=1+1", "=1+1" },
        { "+1", "+1" },
        { "-1", "-1" },
        { "@SUM(A1)", "@SUM(A1)" },
        { "\tx", "\tx" },
        { "\rx", "\"\rx\"" },
        { "\nx", "\"\nx\"" },
        { "\uFF1D1", "\uFF1D1" },
        { "\uFF0B1", "\uFF0B1" },
        { "\uFF0D1", "\uFF0D1" },
        { "\uFF20x", "\uFF20x" },
    };

    [Theory]
    [MemberData(nameof(PrefixedFormulaStarts))]
    public async Task ExportAsync_FreeTextStartingWithAFormulaStart_WritesTheQuotePrefix(
        string value,
        string written
    )
    {
        // Act
        var (report, text) = await ExportAsync([new Note(value)], s_notes, s_neutralizing);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(written, text);
    }

    [Theory]
    [MemberData(nameof(UnchangedFormulaStarts))]
    public async Task ExportAsync_FormulaStartWithoutTheOption_WritesTheTextUnchanged(
        string value,
        string written
    )
    {
        // Act
        var (report, text) = await ExportAsync([new Note(value)], s_notes, new CsvExportOptions());

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(written, text);
    }

    [Theory]
    [InlineData("a=1")]
    [InlineData("x-1")]
    [InlineData(" =1")]
    [InlineData("5")]
    [InlineData("'")]
    [InlineData("'a")]
    public async Task ExportAsync_FreeTextWithoutAFormulaStart_WritesTheTextUnchanged(
        string value
    )
    {
        // Act
        var (report, text) = await ExportAsync([new Note(value)], s_notes, s_neutralizing);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(value, text);
    }

    [Theory]
    [InlineData("'=1", "''=1")]
    [InlineData("''-1", "'''-1")]
    public async Task ExportAsync_OwnQuotesBeforeAFormulaStart_WriteOneMoreQuote(
        string value,
        string written
    )
    {
        // Act
        var (report, text) = await ExportAsync([new Note(value)], s_notes, s_neutralizing);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(written, text);
    }

    [Fact]
    public async Task ExportAsync_FormulaStartWithADelimiter_WritesThePrefixInsideTheQuotes()
    {
        // Act
        var (report, text) = await ExportAsync([new Note("=1,\"2\"")], s_notes, s_neutralizing);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal("\"'=1,\"\"2\"\"\"", text);
    }

    [Fact]
    public async Task ExportAsync_SignedNumbersDurationAndEnumNumber_WriteNoPrefix()
    {
        // Arrange
        var map = TabularMap
            .For<Measures>()
            .Column(x => x.Count, index: 0)
            .Column(x => x.Ratio, index: 1)
            .Column(x => x.Amount, index: 2)
            .Column(x => x.Duration, index: 3)
            .Column(x => x.Direction, index: 4, configure: c => c.ExportAsNumber())
            .Build();

        // Act
        var (report, text) = await ExportAsync(
            [new Measures(-5, -2.5, -3m, TimeSpan.FromHours(-1), Direction.Down)],
            map,
            s_neutralizing);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal("-5,-2.5,-3,-01:00:00,-1", text);
    }

    [Fact]
    public async Task ExportAsync_SameSignedTextInAStringAndANumberField_PrefixesOnlyTheString()
    {
        // Arrange
        var map = TabularMap
            .For<Labeled>()
            .Column(x => x.Label, index: 0)
            .Column(x => x.Count, index: 1)
            .Build();

        // Act
        var (report, text) = await ExportAsync([new Labeled("-5", -5)], map, s_neutralizing);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal("'-5,-5", text);
    }

    [Fact]
    public async Task ExportAsync_CharacterAndRuneWithAFormulaStart_WriteThePrefix()
    {
        // Arrange
        var map = TabularMap
            .For<Letters>()
            .Column(x => x.Letter, index: 0)
            .Column(x => x.Symbol, index: 1)
            .Build();

        // Act
        var (report, text) = await ExportAsync([new Letters('=', new Rune('@'))], map, s_neutralizing);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal("'=,'@", text);
    }

    [Fact]
    public async Task ExportAsync_EnumAndBooleanLabelsWithAFormulaStart_WriteThePrefix()
    {
        // Arrange
        var map = TabularMap
            .For<Labels>()
            .Column(x => x.Direction, index: 0, configure: c => c.TranslationKeys(value => $"direction.{value}"))
            .Column(x => x.Flag, index: 1, configure: c => c.TrueText("+yes"))
            .Build();

        // Act
        var (report, text) = await ExportAsync(
            [new Labels(Direction.Up, true)],
            map,
            s_neutralizing with { Translations = Translated() });

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal("'=Up,'+yes", text);
    }

    [Fact]
    public async Task ExportAsync_NullTextOfANumberFieldWithAFormulaStart_WritesThePrefix()
    {
        // Arrange
        var map = TabularMap
            .For<Optional>()
            .Column(x => x.Count, index: 0, configure: c => c.NullText("-"))
            .Build();

        // Act
        var (report, text) = await ExportAsync([new Optional(null)], map, s_neutralizing);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal("'-", text);
    }

    [Fact]
    public async Task ExportAsync_HeaderWithAFormulaStart_WritesThePrefix()
    {
        // Act
        var (report, text) = await ExportAsync(
            [new Note("a")],
            HeaderMap(),
            s_neutralizing with { WriteHeader = true });

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal("'=Total\r\na", text);
    }

    [Fact]
    public async Task ExportAsync_HeaderWithAFormulaStartWithoutTheOption_WritesTheHeaderUnchanged()
    {
        // Act
        var (report, text) = await ExportAsync(
            [new Note("a")],
            HeaderMap(),
            new CsvExportOptions { WriteHeader = true });

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal("=Total\r\na", text);
    }

    private static TabularMap<Note> HeaderMap() => TabularMap
        .For<Note>()
        .Column(x => x.Text, index: 0, configure: c => c.Header("=Total"))
        .Build();

    private static Dictionary<string, string> Translated() => new()
    {
        ["direction.Up"] = "=Up",
        ["direction.Down"] = "Down",
    };

    /// <summary>Exports the rows as CSV and returns the report and the written text.</summary>
    private static async Task<(ExportReport Report, string Text)> ExportAsync<T>(
        IEnumerable<T> rows,
        TabularMap<T> map,
        CsvExportOptions options
    ) => await ExportAsync(s_csv, rows, map, options);

    /// <summary>Exports the rows as CSV through the given format and returns the report and the written text.</summary>
    private static async Task<(ExportReport Report, string Text)> ExportAsync<T>(
        CsvFormat format,
        IEnumerable<T> rows,
        TabularMap<T> map,
        CsvExportOptions options
    )
    {
        var target = new MemoryStream();
        var report = await format.ExportAsync(rows, map, target, options, Token);

        return (report, TestInput.Utf8Text(target));
    }

    private sealed record Note(string? Text);

    private sealed record Measures(
        int Count,
        double Ratio,
        decimal Amount,
        TimeSpan Duration,
        Direction Direction
    );

    private sealed record Labeled(
        string Label,
        int Count
    );

    private sealed record Letters(
        char Letter,
        Rune Symbol
    );

    private sealed record Labels(
        Direction Direction,
        bool Flag
    );

    private sealed record Optional(int? Count);
}
