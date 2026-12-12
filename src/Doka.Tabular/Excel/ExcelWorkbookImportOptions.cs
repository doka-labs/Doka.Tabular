namespace Doka.Tabular.Excel;

/// <summary>Call-wide settings of a multi-sheet import; sheet options override them per sheet.</summary>
[PublicAPI]
public sealed record ExcelWorkbookImportOptions
{
    /// <summary>Gets the error strategy; the default is <see cref="ImportStrategy.Strict" />.</summary>
    public ImportStrategy? Strategy { get; init; }

    /// <summary>Gets the column binding; the default is <see cref="ColumnBinding.ByIndex" />.</summary>
    public ColumnBinding? Binding { get; init; }

    /// <summary>Gets whether all text fields are trimmed; a field can override it with <c>Trim(bool)</c>.</summary>
    public bool? TrimFields { get; init; }

    /// <summary>Gets the culture of numbers and dates as text; the default is the invariant culture.</summary>
    public CultureInfo? Culture { get; init; }

    /// <summary>
    /// Gets the texts of the translation keys of the map. Each call takes them at its start; later changes of the
    /// dictionary apply to the next call.
    /// </summary>
    public IReadOnlyDictionary<string, string>? Translations { get; init; }

    /// <summary>Gets the behavior for missing translation keys of headers.</summary>
    public MissingTranslationBehavior? MissingTranslation { get; init; }

    /// <summary>Gets a normalization of header texts for header-name binding; it replaces trimming on both sides.</summary>
    public Func<string, string>? NormalizeHeader { get; init; }

    /// <summary>Gets the limit of error details; <see langword="null" /> means no limit.</summary>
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

    /// <summary>Gets the expected Excel variant.</summary>
    public ExcelVariant? ExpectedVariant { get; init; }

    /// <summary>
    /// Gets the progress that receives the reports of this call, see <see cref="TabularProgress" />;
    /// <see langword="null" /> reports nothing. The import calls its Report method directly between two steps; an
    /// exception of the callback fails the call with <see cref="TabularErrorCodes.Callback.Failed" />.
    /// </summary>
    public IProgress<TabularProgress>? Progress { get; init; }
}
