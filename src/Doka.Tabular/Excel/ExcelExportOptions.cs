namespace Doka.Tabular.Excel;

/// <summary>Per-call settings of an Excel export. Unset values come from the format instance, then from the defaults.</summary>
[PublicAPI]
public sealed record ExcelExportOptions
{
    /// <summary>Gets whether a header row is written; the default is <see langword="false" />.</summary>
    public bool? WriteHeader { get; init; }

    /// <summary>Gets the culture of numbers and dates as text; the default is the invariant culture.</summary>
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

    /// <summary>Gets the sheet name; the default is <c>Export</c>.</summary>
    public TabularSheetName? SheetName { get; init; }

    /// <summary>Gets the layout.</summary>
    public ExcelLayoutOptions? Layout { get; init; }

    /// <summary>
    /// Gets the progress that receives the reports of this call, see <see cref="TabularProgress" />;
    /// <see langword="null" /> reports nothing. The export calls its Report method directly between two steps; an
    /// exception of the callback fails the call with <see cref="TabularErrorCodes.Callback.Failed" />.
    /// Progress is a setting of the call only: set in the defaults of the format instance, it is a configuration
    /// error of every call.
    /// </summary>
    public IProgress<TabularProgress>? Progress { get; init; }
}
