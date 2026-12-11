namespace Doka.Tabular.Csv.Tests;

/// <summary>
/// Settings of the CSV dialect: forbidden delimiters, the byte order mark of other encodings, encoding errors of
/// headers, and the defaults of the format instance under per-call settings.
/// </summary>
public sealed class CsvDialectTests
{
    private static readonly TabularMap<Pair> s_map = TabularMap
        .For<Pair>()
        .Column(x => x.First, index: 0)
        .Column(x => x.Second, index: 1)
        .Build();

    private static readonly Dictionary<string, string> s_otherTranslation = new() { ["other"] = "Other" };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData('"')]
    [InlineData('\r')]
    [InlineData('\n')]
    public async Task ImportAsync_DelimiterThatStructuresRecords_IsAConfigurationErrorBeforeReading(
        char delimiter
    )
    {
        // Act
        var report = await new CsvFormat(new CsvFormatOptions()).ImportAsync(
            TestInput.Utf8("a,b"),
            s_map,
            new CsvImportOptions { Delimiter = delimiter },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Equal(
            TabularErrorCodes.Configuration.Invalid,
            Assert.Single(report.Errors)
                .Code);

        Assert.Equal(0, report.RowsRead);
    }

    [Theory]
    [InlineData('"')]
    [InlineData('\r')]
    [InlineData('\n')]
    public async Task ExportAsync_DelimiterThatStructuresRecords_IsAConfigurationErrorWithoutOutput(
        char delimiter
    )
    {
        // Arrange
        var target = new MemoryStream();

        // Act
        var report = await new CsvFormat(new CsvFormatOptions()).ExportAsync(
            [new Pair("a", "b")],
            s_map,
            target,
            new CsvExportOptions { Delimiter = delimiter },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.Equal(TabularErrorCodes.Configuration.Invalid, report.FatalError?.Code);
        Assert.Equal(0, target.Length);
    }

    [Fact]
    public async Task ExportAsync_ByteOrderMarkRequestedForLatin1_WritesNoByteOrderMark()
    {
        // Arrange
        var target = new MemoryStream();

        // Act
        var report = await new CsvFormat(new CsvFormatOptions()).ExportAsync(
            [new Pair("\u00e4", "b")],
            s_map,
            target,
            new CsvExportOptions
            {
                Encoding = Encoding.Latin1,
                WriteBom = true,
            },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal("E4-2C-62", BitConverter.ToString(target.ToArray()));
    }

    [Fact]
    public async Task ExportAsync_HeaderTheEncodingCannotWrite_FailsWithTheHeaderLocationWithoutRecordNumber()
    {
        // Arrange
        var map = TabularMap
            .For<Pair>()
            .Column(x => x.First, index: 0, configure: c => c.Header("A"))
            .Column(x => x.Second, index: 1, configure: c => c.Header("\u674e"))
            .Build();

        // Act
        var report = await new CsvFormat(new CsvFormatOptions()).ExportAsync(
            [new Pair("a", "b")],
            map,
            new MemoryStream(),
            new CsvExportOptions
            {
                Encoding = Encoding.Latin1,
                WriteHeader = true,
            },
            Token);

        // Assert
        var error = report.FatalError ?? Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Parsing.InvalidEncoding, error.Code);
        Assert.Contains("header", error.Message, StringComparison.Ordinal);
        Assert.Equal(
            (1L, null, 1),
            (error.Location.RowNumber, error.Location.RecordNumber, error.Location.ColumnIndex));
    }

    [Fact]
    public async Task ExportAsync_ErrorAfterAnEmptyAndAMultilineValue_NamesThePhysicalLineOfTheFailingField()
    {
        // Arrange
        var map = TabularMap
            .For<Triple>()
            .Column(x => x.First, index: 0)
            .Column(x => x.Second, index: 1)
            .Column(x => x.Third, index: 2)
            .Build();

        // Act
        var report = await new CsvFormat(new CsvFormatOptions()).ExportAsync(
            [new Triple(null, "a\nb", "\u674e")],
            map,
            new MemoryStream(),
            new CsvExportOptions { Encoding = Encoding.Latin1 },
            Token);

        // Assert
        var location = (report.FatalError ?? Assert.Single(report.Errors)).Location;
        Assert.Equal(
            (2L, 1L, 2),
            (location.RowNumber!.Value, location.RecordNumber!.Value, location.ColumnIndex!.Value));
    }

    [Fact]
    public async Task ExportAsync_ErrorAfterAnAbsentNestedRecordAndAMultilineValue_NamesThePhysicalLine()
    {
        // Arrange
        var map = TabularMap
            .For<Holder>()
            .Column(x => x.Note, index: 0)
            .Nested(
                x => x.Inner,
                TabularMap
                    .For<Pair>()
                    .Column(x => x.First, index: 0)
                    .Column(x => x.Second, index: 1)
                    .Build(),
                e => e.StartIndex(1))
            .Column(x => x.Last, index: 3)
            .Build();

        // Act
        var report = await new CsvFormat(new CsvFormatOptions()).ExportAsync(
            [new Holder("a\nb", null, "\u674e")],
            map,
            new MemoryStream(),
            new CsvExportOptions { Encoding = Encoding.Latin1 },
            Token);

        // Assert
        var location = (report.FatalError ?? Assert.Single(report.Errors)).Location;
        Assert.Equal(
            (2L, 1L, 3),
            (location.RowNumber!.Value, location.RecordNumber!.Value, location.ColumnIndex!.Value));
    }

    [Fact]
    public async Task ImportAsync_CallSettingsWithoutMissingTranslation_KeepTheMissingTranslationOfTheFormat()
    {
        // Arrange
        var format = new CsvFormat(
            new CsvFormatOptions
            {
                Import = new CsvImportOptions
                {
                    Translations = s_otherTranslation,
                    MissingTranslation = MissingTranslationBehavior.UseFixedText,
                },
            });

        // Act
        var report = await format.ImportAsync(
            TestInput.Utf8("Left,Right\na,b"),
            TranslatedMap(),
            new CsvImportOptions { Binding = ColumnBinding.ByHeaderName },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Pair("a", "b")], report.Items);
    }

    [Fact]
    public async Task ImportAsync_CallSettingWithMissingTranslation_OverridesTheMissingTranslationOfTheFormat()
    {
        // Arrange
        var format = new CsvFormat(
            new CsvFormatOptions
            {
                Import = new CsvImportOptions
                {
                    Translations = s_otherTranslation,
                    MissingTranslation = MissingTranslationBehavior.UseFixedText,
                },
            });

        // Act
        var report = await format.ImportAsync(
            TestInput.Utf8("Left,Right\na,b"),
            TranslatedMap(),
            new CsvImportOptions
            {
                Binding = ColumnBinding.ByHeaderName,
                MissingTranslation = MissingTranslationBehavior.Error,
            },
            Token);

        // Assert
        Assert.Equal(ReportStatus.Failed, report.Status);
        Assert.NotEmpty(report.Errors);
        Assert.All(report.Errors, error => Assert.Equal(TabularErrorCodes.Translation.Missing, error.Code));
        Assert.Equal(0, report.RowsRead);
    }

    private static TabularMap<Pair> TranslatedMap() => TabularMap
        .For<Pair>()
        .Column(
            x => x.First,
            index: 0,
            configure: c => c
                .Header("Left")
                .HeaderTranslationKey("left"))
        .Column(
            x => x.Second,
            index: 1,
            configure: c => c
                .Header("Right")
                .HeaderTranslationKey("right"))
        .Build();

    private sealed record Pair(
        string First,
        string Second
    );

    private sealed record Holder(
        string Note,
        Pair? Inner,
        string Last
    );

    private sealed record Triple(
        string? First,
        string Second,
        string Third
    );
}
