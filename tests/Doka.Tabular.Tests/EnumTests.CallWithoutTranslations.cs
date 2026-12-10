namespace Doka.Tabular.Tests;

/// <summary>
/// Translation keys of enums that the call cannot resolve, because it passes no translations or translations without
/// the key: both follow <c>MissingTranslation</c>. The export fails by default and writes the fixed texts when allowed;
/// the import reads the fixed texts either way.
/// </summary>
public sealed partial class EnumTests
{
    public static TheoryData<TabularType, bool> TypesWithAndWithoutTranslations => new()
    {
        { TabularType.Csv, false },
        { TabularType.Csv, true },
        { TabularType.Excel, false },
        { TabularType.Excel, true },
    };

    [Theory]
    [MemberData(nameof(TypesWithAndWithoutTranslations))]
    public async Task ExportAsync_FlagsWithUnresolvedTranslationKeys_IsAMissingTranslation(
        TabularType type,
        bool withTranslations
    )
    {
        // Act
        var (report, text) = await ExportTextAsync(
            type,
            NoZero.Read | NoZero.Write,
            Map<NoZero>(c => c.TranslationKeys(value => $"rights.{value}")),
            Unresolved(withTranslations, MissingTranslationBehavior.Error));

        // Assert
        var error = report.FatalError ?? Assert.Single(report.Errors);
        Assert.Equal((TabularErrorCodes.Translation.Missing, TabularErrorKind.Configuration), (error.Code, error.Kind));

        Assert.Equal("The translation key rights.Read is missing.", error.Message);
        Assert.Null(text);
    }

    [Theory]
    [MemberData(nameof(TypesWithAndWithoutTranslations))]
    public async Task ExportAsync_FlagsWithUnresolvedTranslationKeysAndFixedTexts_WritesTheMemberNames(
        TabularType type,
        bool withTranslations
    )
    {
        // Act
        var (report, text) = await ExportTextAsync(
            type,
            NoZero.Read | NoZero.Write,
            Map<NoZero>(c => c.TranslationKeys(value => $"rights.{value}")),
            Unresolved(withTranslations, MissingTranslationBehavior.UseFixedText));

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal("Read,Write", text);
    }

    [Theory]
    [MemberData(nameof(TypesWithAndWithoutTranslations))]
    public async Task ExportAsync_FlagsZeroWithAnUnresolvedTranslationKeyAndFixedTexts_IsAMissingTranslation(
        TabularType type,
        bool withTranslations
    )
    {
        // Act
        var (report, text) = await ExportTextAsync(
            type,
            (NoZero)0,
            Map<NoZero>(c => c.TranslationKeys(value => $"rights.{value}")),
            Unresolved(withTranslations, MissingTranslationBehavior.UseFixedText));

        // Assert
        var error = report.FatalError ?? Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Translation.Missing, error.Code);
        Assert.Equal("The translation key rights.0 is missing.", error.Message);
        Assert.Null(text);
    }

    [Theory]
    [MemberData(nameof(TypesWithAndWithoutTranslations))]
    public async Task ExportAsync_EnumWithAnUnresolvedTranslationKey_IsAMissingTranslation(
        TabularType type,
        bool withTranslations
    )
    {
        // Act
        var (report, text) = await ExportTextAsync(
            type,
            OrderBy.Ascending,
            Map<OrderBy>(c => c.TranslationKeys(value => $"order.{value}")),
            Unresolved(withTranslations, MissingTranslationBehavior.Error));

        // Assert
        var error = report.FatalError ?? Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Translation.Missing, error.Code);
        Assert.Equal("The translation key order.Ascending is missing.", error.Message);
        Assert.Null(text);
    }

    [Theory]
    [MemberData(nameof(TypesWithAndWithoutTranslations))]
    public async Task ExportAsync_EnumWithAnUnresolvedTranslationKeyAndFixedTexts_WritesTheAttributeText(
        TabularType type,
        bool withTranslations
    )
    {
        // Act
        var (report, text) = await ExportTextAsync(
            type,
            OrderBy.Ascending,
            Map<OrderBy>(c => c.TranslationKeys(value => $"order.{value}")),
            Unresolved(withTranslations, MissingTranslationBehavior.UseFixedText));

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal("asc", text);
    }

    [Theory]
    [MemberData(nameof(TypesWithAndWithoutTranslations))]
    public async Task ExportAsync_AliasWithAnUnresolvedTranslationKeyAndFixedTexts_WritesTheExportAlias(
        TabularType type,
        bool withTranslations
    )
    {
        // Act
        var (report, text) = await ExportTextAsync(
            type,
            AliasStatus.Enabled,
            Map<AliasStatus>(c => c
                .TranslationKeys(value => $"status.{value}")
                .ExportAlias(nameof(AliasStatus.Enabled))),
            Unresolved(withTranslations, MissingTranslationBehavior.UseFixedText));

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal(nameof(AliasStatus.Enabled), text);
    }

    [Theory]
    [MemberData(nameof(TypesWithAndWithoutTranslations))]
    public async Task ImportAsync_EnumWithAnUnresolvedTranslationKey_ReadsTheFixedText(
        TabularType type,
        bool withTranslations
    )
    {
        // Act
        var report = await ReadAsync(
            type,
            "asc",
            Map<OrderBy>(c => c.TranslationKeys(value => $"order.{value}")),
            new TabularImportOptions
            {
                Translations = withTranslations
                    ? new Dictionary<string, string> { ["other"] = "Other" }
                    : null,
            });

        // Assert
        Assert.Equal(OrderBy.Ascending, ValueOf(report));
    }

    /// <summary>Export options whose translations do not contain the keys of the map, or no translations at all.</summary>
    private static TabularExportOptions Unresolved(
        bool withTranslations,
        MissingTranslationBehavior missingTranslation
    ) => new()
    {
        Translations = withTranslations
            ? new Dictionary<string, string> { ["other"] = "Other" }
            : null,
        MissingTranslation = missingTranslation,
    };
}
