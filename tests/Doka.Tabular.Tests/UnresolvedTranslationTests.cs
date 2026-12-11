using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>
/// Translation keys of headers, header prefixes, Boolean texts, and null texts that the call cannot resolve, because it
/// passes no translations or translations without the key: both follow <c>MissingTranslation</c>, in CSV and Excel.
/// </summary>
public sealed class UnresolvedTranslationTests
{
    private static readonly TabularMap<Resident> s_residents = TabularMap
        .For<Resident>()
        .Column(
            x => x.Name,
            index: 0,
            configure: c => c
                .Header("Name")
                .HeaderTranslationKey("name"))
        .Nested(
            x => x.Home,
            TabularMap
                .For<Place>()
                .Column(x => x.City, index: 0, configure: c => c.Header("City"))
                .Build(),
            e => e
                .StartIndex(1)
                .HeaderPrefix("Home ")
                .HeaderPrefixTranslationKey("home"))
        .Build();

    private static readonly TabularMap<Switch> s_switches = TabularMap
        .For<Switch>()
        .Column(x => x.On, index: 0, configure: c => c.TranslationKeys("on.true", "on.false"))
        .Build();

    private static readonly TabularMap<Note> s_notes = TabularMap
        .For<Note>()
        .Column(
            x => x.Text,
            index: 0,
            configure: c => c
                .NullText("-")
                .EmptyTranslationKey("none"))
        .Build();

    public static TheoryData<TabularType, bool> TypesWithAndWithoutTranslations => new()
    {
        { TabularType.Csv, false },
        { TabularType.Csv, true },
        { TabularType.Excel, false },
        { TabularType.Excel, true },
    };

    [Theory]
    [MemberData(nameof(TypesWithAndWithoutTranslations))]
    public async Task ExportAsync_HeadersWithUnresolvedTranslationKeys_FailBeforeWriting(
        TabularType type,
        bool withTranslations
    )
    {
        // Arrange
        var target = new MemoryStream();

        // Act
        var report = await Export.ExportAsync(
            [new Resident("Ada", new Place("Bonn"))],
            s_residents,
            target,
            type,
            Unresolved(withTranslations, MissingTranslationBehavior.Error) with { WriteHeader = true },
            Token);

        // Assert
        var error = report.FatalError ?? report.Errors[0];
        Assert.Equal((TabularErrorCodes.Translation.Missing, TabularErrorKind.Configuration), (error.Code, error.Kind));

        Assert.Equal("The translation key name is missing.", error.Message);
        Assert.Equal(0, target.Length);
    }

    [Theory]
    [MemberData(nameof(TypesWithAndWithoutTranslations))]
    public async Task ExportAsync_HeadersWithUnresolvedTranslationKeysAndFixedTexts_WriteTheFixedHeaders(
        TabularType type,
        bool withTranslations
    )
    {
        // Act
        var report = await Export.ExportAsync(
            [new Resident("Ada", new Place("Bonn"))],
            s_residents,
            type,
            Unresolved(withTranslations, MissingTranslationBehavior.UseFixedText) with { WriteHeader = true },
            Token);

        // Assert
        Assert.Equal(["Name", "Home City"], Cells(type, report.File!)[0]);
    }

    [Theory]
    [MemberData(nameof(TypesWithAndWithoutTranslations))]
    public async Task ImportAsync_HeaderNamesWithUnresolvedTranslationKeys_FailBeforeReading(
        TabularType type,
        bool withTranslations
    )
    {
        // Act
        var report = await Import.ImportAsync(
            Create(type, ["Name", "Home City"], ["Ada", "Bonn"]),
            type,
            s_residents,
            UnresolvedImport(withTranslations, MissingTranslationBehavior.Error),
            Token);

        // Assert
        Assert.Equal(TabularErrorCodes.Translation.Missing, report.Errors[0].Code);
        Assert.Equal(0, report.RowsRead);
    }

    [Theory]
    [MemberData(nameof(TypesWithAndWithoutTranslations))]
    public async Task ImportAsync_HeaderNamesWithUnresolvedTranslationKeysAndFixedTexts_BindTheFixedHeaders(
        TabularType type,
        bool withTranslations
    )
    {
        // Act
        var report = await Import.ImportAsync(
            Create(type, ["Home City", "Name"], ["Bonn", "Ada"]),
            type,
            s_residents,
            UnresolvedImport(withTranslations, MissingTranslationBehavior.UseFixedText),
            Token);

        // Assert
        Assert.Equal([new Resident("Ada", new Place("Bonn"))], report.Items);
    }

    [Theory]
    [MemberData(nameof(TypesWithAndWithoutTranslations))]
    public async Task ExportAsync_BooleanWithUnresolvedTranslationKeys_IsAMissingTranslationAtTheRow(
        TabularType type,
        bool withTranslations
    )
    {
        // Act
        var report = await Export.ExportAsync(
            [new Switch(true)],
            s_switches,
            new MemoryStream(),
            type,
            Unresolved(withTranslations, MissingTranslationBehavior.Error),
            Token);

        // Assert
        var error = report.FatalError ?? report.Errors[0];
        Assert.Equal(
            (TabularErrorCodes.Translation.Missing, "The translation key on.true is missing.", 1L),
            (error.Code, error.Message, error.Location.RowNumber!.Value));
    }

    [Theory]
    [MemberData(nameof(TypesWithAndWithoutTranslations))]
    public async Task ExportAsync_BooleanWithUnresolvedTranslationKeysAndFixedTexts_WritesTheStandardText(
        TabularType type,
        bool withTranslations
    )
    {
        // Act
        var report = await Export.ExportAsync(
            [new Switch(true), new Switch(false)],
            s_switches,
            type,
            Unresolved(withTranslations, MissingTranslationBehavior.UseFixedText),
            Token);

        // Assert
        Assert.Equal(
            ["true", "false"],
            Cells(type, report.File!)
                .Select(row => row[0]));
    }

    [Theory]
    [MemberData(nameof(TypesWithAndWithoutTranslations))]
    public async Task ImportAsync_BooleanWithUnresolvedTranslationKeys_ReadsTheStandardText(
        TabularType type,
        bool withTranslations
    )
    {
        // Act
        var report = await Import.ImportAsync(
            Create(type, ["true"], ["false"]),
            type,
            s_switches,
            UnresolvedImport(withTranslations, MissingTranslationBehavior.Error) with
            {
                Binding = ColumnBinding.ByIndex,
            },
            Token);

        // Assert
        Assert.Equal([new Switch(true), new Switch(false)], report.Items);
    }

    [Theory]
    [MemberData(nameof(TypesWithAndWithoutTranslations))]
    public async Task ExportAsync_NullWithAnUnresolvedEmptyTranslationKey_IsAMissingTranslationAtTheRow(
        TabularType type,
        bool withTranslations
    )
    {
        // Act
        var report = await Export.ExportAsync(
            [new Note(null)],
            s_notes,
            new MemoryStream(),
            type,
            Unresolved(withTranslations, MissingTranslationBehavior.Error),
            Token);

        // Assert
        var error = report.FatalError ?? report.Errors[0];
        Assert.Equal(
            (TabularErrorCodes.Translation.Missing, "The translation key none is missing."),
            (error.Code, error.Message));
    }

    [Theory]
    [MemberData(nameof(TypesWithAndWithoutTranslations))]
    public async Task ExportAsync_NullWithAnUnresolvedEmptyTranslationKeyAndFixedTexts_WritesTheNullText(
        TabularType type,
        bool withTranslations
    )
    {
        // Act
        var report = await Export.ExportAsync(
            [new Note(null)],
            s_notes,
            type,
            Unresolved(withTranslations, MissingTranslationBehavior.UseFixedText),
            Token);

        // Assert
        Assert.Equal(
            ["-"],
            Cells(type, report.File!)
                .Select(row => row[0]));
    }

    [Theory]
    [MemberData(nameof(TypesWithAndWithoutTranslations))]
    public async Task ImportAsync_NullWithAnUnresolvedEmptyTranslationKey_ReadsTheNullText(
        TabularType type,
        bool withTranslations
    )
    {
        // Act
        var report = await Import.ImportAsync(
            Create(type, ["-"], ["x"]),
            type,
            s_notes,
            UnresolvedImport(withTranslations, MissingTranslationBehavior.Error) with
            {
                Binding = ColumnBinding.ByIndex,
            },
            Token);

        // Assert
        Assert.Equal([new Note(null), new Note("x")], report.Items);
    }

    /// <summary>Export options whose translations do not contain the keys of the maps, or no translations at all.</summary>
    private static TabularExportOptions Unresolved(
        bool withTranslations,
        MissingTranslationBehavior missingTranslation
    ) => new()
    {
        Translations = Translations(withTranslations),
        MissingTranslation = missingTranslation,
    };

    /// <summary>Header-name import options whose translations do not contain the keys, or no translations at all.</summary>
    private static TabularImportOptions UnresolvedImport(
        bool withTranslations,
        MissingTranslationBehavior missingTranslation
    ) => new()
    {
        Binding = ColumnBinding.ByHeaderName,
        Translations = Translations(withTranslations),
        MissingTranslation = missingTranslation,
    };

    private static Dictionary<string, string>? Translations(
        bool withTranslations
    ) => withTranslations
        ? new Dictionary<string, string> { ["other"] = "Other" }
        : null;

    private sealed record Resident(
        string Name,
        Place Home
    );

    private sealed record Place(string City);

    private sealed record Switch(bool On);

    private sealed record Note(string? Text);
}
