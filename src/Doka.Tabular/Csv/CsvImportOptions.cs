using System.Text;

namespace Doka.Tabular.Csv;

/// <summary>Per-call settings of a CSV import. Unset values come from the format instance, then from the defaults.</summary>
[PublicAPI]
public sealed record CsvImportOptions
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

    /// <summary>Gets the source key for duplicate detection without a write target.</summary>
    public TabularSourceKey? SourceKey { get; init; }

    /// <summary>Gets the field delimiter; the default is the comma.</summary>
    public char? Delimiter { get; init; }

    /// <summary>
    /// Gets the delimiters the import chooses from by the content, instead of a fixed <see cref="Delimiter" />. The
    /// header record, or the first 20 records without a header, decide: the one candidate that splits every inspected
    /// record into the same number of fields above one is used; without any candidate in the records the first one.
    /// Several fitting candidates, or none while one occurs, end the import with
    /// <see cref="TabularErrorCodes.Schema.FormatMismatch" />. The list names at least one candidate; the candidates
    /// are distinct and are neither a quote, a carriage return, nor a line feed. Setting them and
    /// <see cref="Delimiter" /> in the same options is a configuration error, while one of them set per call replaces
    /// the other from the format instance.
    /// </summary>
    public IReadOnlyList<char>? DelimiterCandidates { get; init; }

    /// <summary>Gets the encoding; the default is UTF-8 without replacement of invalid bytes.</summary>
    public Encoding? Encoding { get; init; }

    /// <summary>Gets whether a line break inside a quoted field is field content; the default is <see langword="true" />.</summary>
    public bool? AllowLineBreaksInFields { get; init; }

    /// <summary>Gets whether only CRLF separates records; a single LF is then a syntax error.</summary>
    public bool? RequireCrLf { get; init; }

    /// <summary>Gets whether empty physical lines are records with one empty field instead of being skipped.</summary>
    public bool? EmptyLinesAsRecords { get; init; }

    /// <summary>
    /// Gets whether the single quote that an export with <see cref="CsvExportOptions.NeutralizeFormulas" /> puts
    /// before a formula start is removed from every field, headers included; the default is
    /// <see langword="false" />. Exactly one leading quote is removed when the rest of the field starts with
    /// <c>=</c>, <c>+</c>, <c>-</c>, <c>@</c>, a tab, a carriage return, a line feed, or one of their full-width
    /// forms, also behind further quotes; any other field stays unchanged.
    /// </summary>
    public bool? NeutralizeFormulas { get; init; }

    /// <summary>
    /// Gets the progress that receives the reports of this call, see <see cref="TabularProgress" />;
    /// <see langword="null" /> reports nothing. The import calls its Report method directly between two steps; an
    /// exception of the callback fails the call with <see cref="TabularErrorCodes.Callback.Failed" />.
    /// Progress is a setting of the call only: set in the defaults of the format instance, it is a configuration
    /// error of every call.
    /// </summary>
    public IProgress<TabularProgress>? Progress { get; init; }
}
