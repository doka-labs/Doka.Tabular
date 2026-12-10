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

    /// <summary>Gets the field delimiter; the default is the comma.</summary>
    public char? Delimiter { get; init; }

    /// <summary>Gets the encoding; the default is UTF-8.</summary>
    public Encoding? Encoding { get; init; }

    /// <summary>Gets whether a UTF-8 byte order mark is written; the default is <see langword="false" />.</summary>
    public bool? WriteBom { get; init; }
}
