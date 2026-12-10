namespace Doka.Tabular.Tests;

/// <summary>
/// The settings of the common entry points: a value of the inner type of the chosen format wins over the common
/// value, and an unset inner value takes the common one.
/// </summary>
public sealed class CommonOptionsTests
{
    private static readonly TabularMap<Pair> s_map = TabularMap
        .For<Pair>()
        .Column(x => x.Left, index: 0)
        .Column(x => x.Right, index: 1)
        .Build();

    private static readonly Dictionary<string, string> s_commonTexts = new() { ["k"] = "common" };

    private static readonly Dictionary<string, string> s_innerTexts = new() { ["k"] = "inner" };

    private static readonly Func<string, string> s_commonNormalize = text => text.Trim();

    private static readonly Func<string, string> s_innerNormalize = text => text.ToUpperInvariant();

    private static readonly ColumnKey[] s_commonKeys = [ColumnKey.Create("common")];

    private static readonly ColumnKey[] s_innerKeys = [ColumnKey.Create("inner")];

    private static readonly TabularSourceKey s_commonKey = s_map.Key(x => x.Left);

    private static readonly TabularSourceKey s_innerKey = s_map.Key(x => x.Right);

    private static readonly CultureInfo s_commonCulture = CultureInfo.GetCultureInfo("de-DE");

    private static readonly CultureInfo s_innerCulture = CultureInfo.GetCultureInfo("fr-FR");

    [Fact]
    public void ForCsv_ImportWithoutInnerValues_TakesEveryCommonValue()
    {
        // Arrange
        var options = CommonImport() with { Csv = new CsvImportOptions { Delimiter = ';' } };

        // Act
        var merged = options.ForCsv();

        // Assert
        AssertCommon(
            merged.Strategy,
            merged.Binding,
            merged.TrimFields,
            merged.Culture,
            merged.Translations,
            merged.MissingTranslation,
            merged.NormalizeHeader,
            merged.MaxErrorDetails,
            merged.IncludeRejectedRecordLocations,
            merged.SourceKey);

        Assert.Equal(';', merged.Delimiter);
    }

    [Fact]
    public void ForCsv_ImportWithEveryInnerValue_KeepsEveryInnerValue()
    {
        // Arrange
        var options = CommonImport() with
        {
            Csv = new CsvImportOptions
            {
                Strategy = ImportStrategy.Strict,
                Binding = ColumnBinding.ByIndex,
                TrimFields = false,
                Culture = s_innerCulture,
                Translations = s_innerTexts,
                MissingTranslation = MissingTranslationBehavior.Error,
                NormalizeHeader = s_innerNormalize,
                MaxErrorDetails = 2,
                IncludeRejectedRecordLocations = false,
                SourceKey = s_innerKey,
            },
        };

        // Act
        var merged = options.ForCsv();

        // Assert
        AssertInner(
            merged.Strategy,
            merged.Binding,
            merged.TrimFields,
            merged.Culture,
            merged.Translations,
            merged.MissingTranslation,
            merged.NormalizeHeader,
            merged.MaxErrorDetails,
            merged.IncludeRejectedRecordLocations,
            merged.SourceKey);
    }

    [Fact]
    public void ForExcel_ImportWithoutInnerType_TakesEveryCommonValue()
    {
        // Arrange
        var options = CommonImport();

        // Act
        var merged = options.ForExcel();

        // Assert
        AssertCommon(
            merged.Strategy,
            merged.Binding,
            merged.TrimFields,
            merged.Culture,
            merged.Translations,
            merged.MissingTranslation,
            merged.NormalizeHeader,
            merged.MaxErrorDetails,
            merged.IncludeRejectedRecordLocations,
            merged.SourceKey);
    }

    [Fact]
    public void ForExcel_ImportWithEveryInnerValue_KeepsEveryInnerValue()
    {
        // Arrange
        var options = CommonImport() with
        {
            Excel = new ExcelImportOptions
            {
                Strategy = ImportStrategy.Strict,
                Binding = ColumnBinding.ByIndex,
                TrimFields = false,
                Culture = s_innerCulture,
                Translations = s_innerTexts,
                MissingTranslation = MissingTranslationBehavior.Error,
                NormalizeHeader = s_innerNormalize,
                MaxErrorDetails = 2,
                IncludeRejectedRecordLocations = false,
                SourceKey = s_innerKey,
                StartRow = 3,
            },
        };

        // Act
        var merged = options.ForExcel();

        // Assert
        AssertInner(
            merged.Strategy,
            merged.Binding,
            merged.TrimFields,
            merged.Culture,
            merged.Translations,
            merged.MissingTranslation,
            merged.NormalizeHeader,
            merged.MaxErrorDetails,
            merged.IncludeRejectedRecordLocations,
            merged.SourceKey);

        Assert.Equal(3, merged.StartRow);
    }

    [Fact]
    public void ForCsv_ExportWithoutInnerType_TakesEveryCommonValue()
    {
        // Arrange
        var options = CommonExport();

        // Act
        var merged = options.ForCsv();

        // Assert
        Assert.Equal(
            (true, s_commonCulture, s_commonTexts, MissingTranslationBehavior.UseFixedText, s_commonKeys, 5),
            (merged.WriteHeader, merged.Culture, merged.Translations, merged.MissingTranslation, merged.ColumnKeys,
                merged.MaxErrorDetails));
    }

    [Fact]
    public void ForCsv_ExportWithEveryInnerValue_KeepsEveryInnerValue()
    {
        // Arrange
        var options = CommonExport() with
        {
            Csv = new CsvExportOptions
            {
                WriteHeader = false,
                Culture = s_innerCulture,
                Translations = s_innerTexts,
                MissingTranslation = MissingTranslationBehavior.Error,
                ColumnKeys = s_innerKeys,
                MaxErrorDetails = 2,
                Delimiter = ';',
            },
        };

        // Act
        var merged = options.ForCsv();

        // Assert
        Assert.Equal(
            (false, s_innerCulture, s_innerTexts, MissingTranslationBehavior.Error, s_innerKeys, 2, ';'),
            (merged.WriteHeader, merged.Culture, merged.Translations, merged.MissingTranslation, merged.ColumnKeys,
                merged.MaxErrorDetails, merged.Delimiter));
    }

    [Fact]
    public void ForExcel_ExportWithoutInnerType_TakesEveryCommonValue()
    {
        // Arrange
        var options = CommonExport();

        // Act
        var merged = options.ForExcel();

        // Assert
        Assert.Equal(
            (true, s_commonCulture, s_commonTexts, MissingTranslationBehavior.UseFixedText, s_commonKeys, 5),
            (merged.WriteHeader, merged.Culture, merged.Translations, merged.MissingTranslation, merged.ColumnKeys,
                merged.MaxErrorDetails));
    }

    [Fact]
    public void ForExcel_ExportWithEveryInnerValue_KeepsEveryInnerValue()
    {
        // Arrange
        var options = CommonExport() with
        {
            Excel = new ExcelExportOptions
            {
                WriteHeader = false,
                Culture = s_innerCulture,
                Translations = s_innerTexts,
                MissingTranslation = MissingTranslationBehavior.Error,
                ColumnKeys = s_innerKeys,
                MaxErrorDetails = 2,
            },
        };

        // Act
        var merged = options.ForExcel();

        // Assert
        Assert.Equal(
            (false, s_innerCulture, s_innerTexts, MissingTranslationBehavior.Error, s_innerKeys, 2),
            (merged.WriteHeader, merged.Culture, merged.Translations, merged.MissingTranslation, merged.ColumnKeys,
                merged.MaxErrorDetails));
    }

    private static TabularImportOptions CommonImport() => new()
    {
        Strategy = ImportStrategy.Partial,
        Binding = ColumnBinding.ByHeaderName,
        TrimFields = true,
        Culture = s_commonCulture,
        Translations = s_commonTexts,
        MissingTranslation = MissingTranslationBehavior.UseFixedText,
        NormalizeHeader = s_commonNormalize,
        MaxErrorDetails = 5,
        IncludeRejectedRecordLocations = true,
        SourceKey = s_commonKey,
    };

    private static TabularExportOptions CommonExport() => new()
    {
        WriteHeader = true,
        Culture = s_commonCulture,
        Translations = s_commonTexts,
        MissingTranslation = MissingTranslationBehavior.UseFixedText,
        ColumnKeys = s_commonKeys,
        MaxErrorDetails = 5,
    };

    private static void AssertCommon(
        ImportStrategy? strategy,
        ColumnBinding? binding,
        bool? trimFields,
        CultureInfo? culture,
        IReadOnlyDictionary<string, string>? translations,
        MissingTranslationBehavior? missingTranslation,
        Func<string, string>? normalizeHeader,
        int? maxErrorDetails,
        bool? includeRejectedRecordLocations,
        TabularSourceKey? sourceKey
    )
    {
        Assert.Equal(
            (ImportStrategy.Partial, ColumnBinding.ByHeaderName, true, MissingTranslationBehavior.UseFixedText, 5,
                true),
            (strategy, binding, trimFields, missingTranslation, maxErrorDetails, includeRejectedRecordLocations));

        Assert.Same(s_commonCulture, culture);
        Assert.Same(s_commonTexts, translations);
        Assert.Same(s_commonNormalize, normalizeHeader);
        Assert.Same(s_commonKey, sourceKey);
    }

    private static void AssertInner(
        ImportStrategy? strategy,
        ColumnBinding? binding,
        bool? trimFields,
        CultureInfo? culture,
        IReadOnlyDictionary<string, string>? translations,
        MissingTranslationBehavior? missingTranslation,
        Func<string, string>? normalizeHeader,
        int? maxErrorDetails,
        bool? includeRejectedRecordLocations,
        TabularSourceKey? sourceKey
    )
    {
        Assert.Equal(
            (ImportStrategy.Strict, ColumnBinding.ByIndex, false, MissingTranslationBehavior.Error, 2, false),
            (strategy, binding, trimFields, missingTranslation, maxErrorDetails, includeRejectedRecordLocations));

        Assert.Same(s_innerCulture, culture);
        Assert.Same(s_innerTexts, translations);
        Assert.Same(s_innerNormalize, normalizeHeader);
        Assert.Same(s_innerKey, sourceKey);
    }

    // WHY: The map only supplies the two source keys whose settings the tests compare; no test reads or writes a
    // record, so no code creates an instance.
    // ReSharper disable once ClassNeverInstantiated.Local
    private sealed record Pair(
        string Left,
        string Right
    );
}
