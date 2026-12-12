using Doka.Tabular.Csv;
using Doka.Tabular.Excel;

namespace Doka.Tabular;

/// <summary>
/// Per-call settings at the common import entry point: shared settings plus one inner type per format. A value set
/// in the inner type of the chosen format wins, then a value set here, then the prepared format instance.
/// </summary>
[PublicAPI]
public sealed record TabularImportOptions
{
    /// <summary>Gets the error strategy.</summary>
    public ImportStrategy? Strategy { get; init; }

    /// <summary>Gets the column binding.</summary>
    public ColumnBinding? Binding { get; init; }

    /// <summary>Gets whether all text fields are trimmed.</summary>
    public bool? TrimFields { get; init; }

    /// <summary>Gets the culture of numbers and dates as text.</summary>
    public CultureInfo? Culture { get; init; }

    /// <summary>
    /// Gets the texts of the translation keys of the map. Each call takes them at its start; later changes of the
    /// dictionary apply to the next call.
    /// </summary>
    public IReadOnlyDictionary<string, string>? Translations { get; init; }

    /// <summary>Gets the behavior for missing translation keys of headers.</summary>
    public MissingTranslationBehavior? MissingTranslation { get; init; }

    /// <summary>Gets a normalization of header texts for header-name binding.</summary>
    public Func<string, string>? NormalizeHeader { get; init; }

    /// <summary>Gets the limit of error details.</summary>
    public int? MaxErrorDetails { get; init; }

    /// <summary>
    /// Gets whether this call may spill a buffer into a temporary file. The call can only forbid what
    /// <c>AllowSpill</c> of the format instance allows, never allow what it forbids.
    /// </summary>
    public bool? AllowSpill { get; init; }

    /// <summary>
    /// Gets the limit of temporary bytes for this call. The call can only lower <c>MaxTemporaryBytes</c> of the format
    /// instance, never raise it.
    /// </summary>
    public long? MaxTemporaryBytes { get; init; }

    /// <summary>
    /// Gets whether the report lists the coordinates of every record rejected because of its own data errors or by
    /// the write target, also beyond <see cref="MaxErrorDetails" />; the default is <see langword="false" />.
    /// </summary>
    public bool? IncludeRejectedRecordLocations { get; init; }

    /// <summary>
    /// Gets whether the report lists every item of <see cref="ImportReport{T}.Items" /> with the coordinates of its
    /// record in <see cref="ImportReport{T}.ItemLocations" />; the default is <see langword="false" />.
    /// </summary>
    public bool? IncludeItemLocations { get; init; }

    /// <summary>Gets the source key for duplicate detection without a write target.</summary>
    public TabularSourceKey? SourceKey { get; init; }

    /// <summary>
    /// Gets the progress that receives the reports of this call, see <see cref="TabularProgress" />;
    /// <see langword="null" /> reports nothing.
    /// </summary>
    public IProgress<TabularProgress>? Progress { get; init; }

    /// <summary>Gets settings used only when the call imports CSV.</summary>
    public CsvImportOptions? Csv { get; init; }

    /// <summary>Gets settings used only when the call imports Excel.</summary>
    public ExcelImportOptions? Excel { get; init; }

    internal CsvImportOptions ForCsv()
    {
        var inner = Csv ?? new CsvImportOptions();

        return inner with
        {
            Strategy = inner.Strategy ?? Strategy,
            Binding = inner.Binding ?? Binding,
            TrimFields = inner.TrimFields ?? TrimFields,
            Culture = inner.Culture ?? Culture,
            Translations = inner.Translations ?? Translations,
            MissingTranslation = inner.MissingTranslation ?? MissingTranslation,
            NormalizeHeader = inner.NormalizeHeader ?? NormalizeHeader,
            MaxErrorDetails = inner.MaxErrorDetails ?? MaxErrorDetails,
            AllowSpill = inner.AllowSpill ?? AllowSpill,
            MaxTemporaryBytes = inner.MaxTemporaryBytes ?? MaxTemporaryBytes,
            IncludeRejectedRecordLocations = inner.IncludeRejectedRecordLocations ?? IncludeRejectedRecordLocations,
            IncludeItemLocations = inner.IncludeItemLocations ?? IncludeItemLocations,
            SourceKey = inner.SourceKey ?? SourceKey,
            Progress = inner.Progress ?? Progress,
        };
    }

    internal ExcelImportOptions ForExcel()
    {
        var inner = Excel ?? new ExcelImportOptions();

        return inner with
        {
            Strategy = inner.Strategy ?? Strategy,
            Binding = inner.Binding ?? Binding,
            TrimFields = inner.TrimFields ?? TrimFields,
            Culture = inner.Culture ?? Culture,
            Translations = inner.Translations ?? Translations,
            MissingTranslation = inner.MissingTranslation ?? MissingTranslation,
            NormalizeHeader = inner.NormalizeHeader ?? NormalizeHeader,
            MaxErrorDetails = inner.MaxErrorDetails ?? MaxErrorDetails,
            AllowSpill = inner.AllowSpill ?? AllowSpill,
            MaxTemporaryBytes = inner.MaxTemporaryBytes ?? MaxTemporaryBytes,
            IncludeRejectedRecordLocations = inner.IncludeRejectedRecordLocations ?? IncludeRejectedRecordLocations,
            IncludeItemLocations = inner.IncludeItemLocations ?? IncludeItemLocations,
            SourceKey = inner.SourceKey ?? SourceKey,
            Progress = inner.Progress ?? Progress,
        };
    }
}
