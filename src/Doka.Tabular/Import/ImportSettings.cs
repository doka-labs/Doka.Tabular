namespace Doka.Tabular;

/// <summary>Resolved per-call import settings shared by all formats.</summary>
internal sealed class ImportSettings
{
    public required ImportStrategy Strategy { get; init; }

    public required ColumnBinding Binding { get; init; }

    public required bool TrimFields { get; init; }

    public required CultureInfo Culture { get; init; }

    public required IReadOnlyDictionary<string, string>? Translations { get; init; }

    public required MissingTranslationBehavior MissingTranslation { get; init; }

    public required Func<string, string>? NormalizeHeader { get; init; }

    public required int? MaxErrorDetails { get; init; }

    public required bool IncludeRejectedRecordLocations { get; init; }

    /// <summary>Gets whether the report lists the returned items with their source coordinates.</summary>
    public required bool IncludeItemLocations { get; init; }

    public required TabularSourceKey? SourceKey { get; init; }

    /// <summary>Gets the source keys of the write targets; applied together with <see cref="SourceKey" />.</summary>
    public IReadOnlyList<TabularSourceKey> TargetKeys { get; init; } = [];

    /// <summary>Gets the progress of a single-table call; a workbook import reports for all its sheets itself.</summary>
    public IProgress<TabularProgress>? Progress { get; init; }

    public IEnumerable<TabularSourceKey> AllKeys => SourceKey is null
        ? TargetKeys
        : TargetKeys.Prepend(SourceKey);

    /// <summary>Gets the configuration errors of enum settings that are not declared members.</summary>
    public IEnumerable<TabularError> EnumProblems()
    {
        string?[] problems =
        [
            DefinedEnum.Problem(Strategy, nameof(Strategy)),
            DefinedEnum.Problem(Binding, nameof(Binding)),
            DefinedEnum.Problem(MissingTranslation, nameof(MissingTranslation)),
        ];

        return problems
            .OfType<string>()
            .Select(problem => TabularError.Configuration(problem));
    }
}
