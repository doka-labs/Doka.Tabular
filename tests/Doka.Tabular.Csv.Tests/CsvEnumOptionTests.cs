namespace Doka.Tabular.Csv.Tests;

/// <summary>
/// Enum settings of CSV calls: a value outside the declared members is a configuration error of the call, reported
/// before the first read or write, also when it comes from the defaults of the format instance.
/// </summary>
public sealed class CsvEnumOptionTests
{
    private static readonly TabularMap<Pair> s_map = TabularMap
        .For<Pair>()
        .Column(x => x.First, index: 0, configure: c => c.Header("First"))
        .Column(x => x.Second, index: 1, configure: c => c.Header("Second"))
        .Build();

    private static readonly CsvFormat s_csv = new(new CsvFormatOptions());

    private static readonly Dictionary<string, (CsvImportOptions Options, string Setting)> s_importOptions = new()
    {
        ["Strategy"] = (new CsvImportOptions { Strategy = (ImportStrategy)9 }, "Strategy"),
        ["Binding"] = (new CsvImportOptions { Binding = (ColumnBinding)9 }, "Binding"),
        ["MissingTranslation"] = (new CsvImportOptions { MissingTranslation = (MissingTranslationBehavior)9 },
            "MissingTranslation"),
    };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static TheoryData<string> ImportSettings => [.. s_importOptions.Keys];

    [Theory]
    [MemberData(nameof(ImportSettings))]
    public async Task ImportAsync_UndefinedEnumSetting_IsAConfigurationErrorBeforeReading(
        string setting
    )
    {
        // Arrange
        var (options, name) = s_importOptions[setting];

        // Act
        var report = await s_csv.ImportAsync(TestInput.Utf8("First,Second\na,b"), s_map, options, Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Configuration.Invalid, 0L),
            (report.Status, error.Code, report.RowsRead));

        Assert.StartsWith(name + " ", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ImportAsync_UndefinedStrategyInTheFormatDefaults_IsAConfigurationErrorOfTheCall()
    {
        // Arrange
        var format = new CsvFormat(
            new CsvFormatOptions { Import = new CsvImportOptions { Strategy = (ImportStrategy)9 } });

        // Act
        var report = await format.ImportAsync(TestInput.Utf8("a,b"), s_map, Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Configuration.Invalid, 0L),
            (report.Status, Assert.Single(report.Errors)
                .Code, report.RowsRead));
    }

    [Fact]
    public async Task ExportAsync_UndefinedMissingTranslation_IsAConfigurationErrorWithoutOutput()
    {
        // Arrange
        var target = new MemoryStream();

        // Act
        var report = await s_csv.ExportAsync(
            [new Pair("a", "b")],
            s_map,
            target,
            new CsvExportOptions { MissingTranslation = (MissingTranslationBehavior)9 },
            Token);

        // Assert
        Assert.Equal(
            (ReportStatus.Failed, TabularErrorCodes.Configuration.Invalid),
            (report.Status, report.FatalError?.Code));

        Assert.StartsWith("MissingTranslation ", report.FatalError?.Message, StringComparison.Ordinal);
        Assert.Equal(0, target.Length);
    }

    private sealed record Pair(
        string First,
        string Second
    );
}
