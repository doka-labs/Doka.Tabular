namespace Doka.Tabular;

/// <summary>Resolved per-call export settings shared by all formats.</summary>
internal sealed class ExportSettings
{
    public required bool WriteHeader { get; init; }

    public required CultureInfo Culture { get; init; }

    public required IReadOnlyDictionary<string, string>? Translations { get; init; }

    public required MissingTranslationBehavior MissingTranslation { get; init; }

    public required IReadOnlyList<ColumnKey>? ColumnKeys { get; init; }

    /// <summary>Gets the configuration errors of enum settings that are not declared members.</summary>
    public IEnumerable<TabularError> EnumProblems()
    {
        if (DefinedEnum.Problem(MissingTranslation, nameof(MissingTranslation)) is { } problem)
        {
            yield return TabularError.Configuration(problem);
        }
    }
}
