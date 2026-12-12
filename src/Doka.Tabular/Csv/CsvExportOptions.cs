using System.Text;

namespace Doka.Tabular.Csv;

/// <summary>Per-call settings of a CSV export. Unset values come from the format instance, then from the defaults.</summary>
[PublicAPI]
public sealed record CsvExportOptions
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

    /// <summary>Gets the field delimiter; the default is the comma.</summary>
    public char? Delimiter { get; init; }

    /// <summary>Gets the encoding; the default is UTF-8.</summary>
    public Encoding? Encoding { get; init; }

    /// <summary>Gets whether a UTF-8 byte order mark is written; the default is <see langword="false" />.</summary>
    public bool? WriteBom { get; init; }

    /// <summary>
    /// Gets whether free text that a spreadsheet could take as a formula gets a leading single quote; the default is
    /// <see langword="false" />. Free text is a header, the value of a <see cref="string" />, <see cref="char" />, or
    /// <see cref="System.Text.Rune" /> field, a label of an enum or Boolean value, and a null text. It gets the quote
    /// when it starts with <c>=</c>, <c>+</c>, <c>-</c>, <c>@</c>, a tab, a carriage return, a line feed, or one of
    /// their full-width forms, also behind quotes of its own. Numbers, dates, times, and identifiers stay unchanged.
    /// The quote is part of the written data; an import with
    /// <see cref="CsvImportOptions.NeutralizeFormulas" /> removes it again.
    /// </summary>
    public bool? NeutralizeFormulas { get; init; }

    /// <summary>
    /// Gets the progress that receives the reports of this call, see <see cref="TabularProgress" />;
    /// <see langword="null" /> reports nothing. The export calls its Report method directly between two steps; an
    /// exception of the callback fails the call with <see cref="TabularErrorCodes.Callback.Failed" />.
    /// Progress is a setting of the call only: set in the defaults of the format instance, it is a configuration
    /// error of every call.
    /// </summary>
    public IProgress<TabularProgress>? Progress { get; init; }
}
