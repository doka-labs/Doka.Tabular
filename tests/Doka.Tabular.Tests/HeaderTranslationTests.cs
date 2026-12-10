using static Doka.Tabular.Tests.Infrastructure.TestFiles;

namespace Doka.Tabular.Tests;

/// <summary>
/// Translated headers of the header-name import: a header with only a translation key binds by its translation or is
/// a translation error, and a translated header prefix without translation is a translation error.
/// </summary>
public sealed class HeaderTranslationTests
{
    private static readonly TabularMap<Named> s_keyOnly = TabularMap
        .For<Named>()
        .Column(x => x.Name, index: 0, configure: c => c.HeaderTranslationKey("name"))
        .Build();

    [Fact]
    public async Task ImportAsync_HeaderWithOnlyATranslationKey_BindsByTheTranslation()
    {
        // Act
        var report = await CsvInstance.ImportAsync(
            TestInput.Utf8("Other,Name\nx,Ada"),
            s_keyOnly,
            ByHeader(new Dictionary<string, string> { ["name"] = "Name" }),
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Named("Ada")], report.Items);
    }

    [Fact]
    public async Task ImportAsync_HeaderWithOnlyAMissingTranslationKey_IsATranslationErrorEvenWithFixedTextFallback()
    {
        // Act
        var report = await CsvInstance.ImportAsync(
            TestInput.Utf8("Name\nAda"),
            s_keyOnly,
            ByHeader(new Dictionary<string, string> { ["other"] = "Other" }) with
            {
                MissingTranslation = MissingTranslationBehavior.UseFixedText,
            },
            Token);

        // Assert
        Assert.Equal(
            TabularErrorCodes.Translation.Missing,
            Assert.Single(report.Errors)
                .Code);

        Assert.Equal(0, report.RowsRead);
    }

    [Fact]
    public async Task ImportAsync_HeaderPrefixWithAMissingTranslation_IsATranslationErrorBeforeReading()
    {
        // Act
        var report = await CsvInstance.ImportAsync(
            TestInput.Utf8("Name,Home City\nAda,Bonn"),
            PrefixedMap(),
            ByHeader(new Dictionary<string, string> { ["other"] = "Other" }),
            Token);

        // Assert
        var error = Assert.Single(report.Errors);
        Assert.Equal(TabularErrorCodes.Translation.Missing, error.Code);
        Assert.Equal("Home.City", error.Location.PropertyPath?.Value);
        Assert.Equal(0, report.RowsRead);
    }

    [Fact]
    public async Task ImportAsync_HeaderPrefixWithItsTranslation_BindsTheTranslatedHeader()
    {
        // Act
        var report = await CsvInstance.ImportAsync(
            TestInput.Utf8("Name,Home City\nAda,Bonn"),
            PrefixedMap(),
            ByHeader(new Dictionary<string, string> { ["home"] = "Home " }),
            Token);

        // Assert
        Assert.Equal(ReportStatus.Succeeded, report.Status);
        Assert.Equal([new Resident("Ada", new Place("Bonn"))], report.Items);
    }

    private static TabularMap<Resident> PrefixedMap() => TabularMap
        .For<Resident>()
        .Column(x => x.Name, index: 0, configure: c => c.Header("Name"))
        .Nested(
            x => x.Home,
            TabularMap
                .For<Place>()
                .Column(x => x.City, index: 0, configure: c => c.Header("City"))
                .Build(),
            e => e
                .StartIndex(1)
                .HeaderPrefixTranslationKey("home"))
        .Build();

    private static CsvImportOptions ByHeader(
        IReadOnlyDictionary<string, string> translations
    ) => new()
    {
        Binding = ColumnBinding.ByHeaderName,
        Translations = translations,
    };

    private sealed record Named(string Name);

    private sealed record Resident(
        string Name,
        Place Home
    );

    private sealed record Place(string City);
}
