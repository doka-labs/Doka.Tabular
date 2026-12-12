using Doka.Tabular.Csv;
using Doka.Tabular.Excel;

namespace Doka.Tabular;

/// <summary>Per-call settings at the common export entry point; precedence as for <see cref="TabularImportOptions" />.</summary>
[PublicAPI]
public sealed record TabularExportOptions
{
    /// <summary>Gets whether a header row is written.</summary>
    public bool? WriteHeader { get; init; }

    /// <summary>Gets the culture of numbers and dates as text.</summary>
    public CultureInfo? Culture { get; init; }

    /// <summary>
    /// Gets the texts of the translation keys of the map. Each call takes them at its start; later changes of the
    /// dictionary apply to the next call.
    /// </summary>
    public IReadOnlyDictionary<string, string>? Translations { get; init; }

    /// <summary>Gets the behavior for missing translation keys.</summary>
    public MissingTranslationBehavior? MissingTranslation { get; init; }

    /// <summary>
    /// Gets the selected columns and their order; <see langword="null" /> writes the full positional layout, and an
    /// empty list writes an empty table without reading the source.
    /// </summary>
    public IReadOnlyList<ColumnKey>? ColumnKeys { get; init; }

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
    /// Gets the progress that receives the reports of this call, see <see cref="TabularProgress" />;
    /// <see langword="null" /> reports nothing.
    /// </summary>
    public IProgress<TabularProgress>? Progress { get; init; }

    /// <summary>Gets settings used only when the call exports CSV.</summary>
    public CsvExportOptions? Csv { get; init; }

    /// <summary>Gets settings used only when the call exports Excel.</summary>
    public ExcelExportOptions? Excel { get; init; }

    internal CsvExportOptions ForCsv()
    {
        var inner = Csv ?? new CsvExportOptions();

        return inner with
        {
            WriteHeader = inner.WriteHeader ?? WriteHeader,
            Culture = inner.Culture ?? Culture,
            Translations = inner.Translations ?? Translations,
            MissingTranslation = inner.MissingTranslation ?? MissingTranslation,
            ColumnKeys = inner.ColumnKeys ?? ColumnKeys,
            MaxErrorDetails = inner.MaxErrorDetails ?? MaxErrorDetails,
            AllowSpill = inner.AllowSpill ?? AllowSpill,
            MaxTemporaryBytes = inner.MaxTemporaryBytes ?? MaxTemporaryBytes,
            Progress = inner.Progress ?? Progress,
        };
    }

    internal ExcelExportOptions ForExcel()
    {
        var inner = Excel ?? new ExcelExportOptions();

        return inner with
        {
            WriteHeader = inner.WriteHeader ?? WriteHeader,
            Culture = inner.Culture ?? Culture,
            Translations = inner.Translations ?? Translations,
            MissingTranslation = inner.MissingTranslation ?? MissingTranslation,
            ColumnKeys = inner.ColumnKeys ?? ColumnKeys,
            MaxErrorDetails = inner.MaxErrorDetails ?? MaxErrorDetails,
            AllowSpill = inner.AllowSpill ?? AllowSpill,
            MaxTemporaryBytes = inner.MaxTemporaryBytes ?? MaxTemporaryBytes,
            Progress = inner.Progress ?? Progress,
        };
    }
}
