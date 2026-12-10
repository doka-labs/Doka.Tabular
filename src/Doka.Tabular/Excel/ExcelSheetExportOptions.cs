namespace Doka.Tabular.Excel;

/// <summary>Settings of one sheet of a multi-sheet export.</summary>
[PublicAPI]
public sealed record ExcelSheetExportOptions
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

    /// <summary>
    /// Gets the selected columns and their order; <see langword="null" /> writes the full positional layout, and an
    /// empty list writes an empty table without reading the source.
    /// </summary>
    public IReadOnlyList<ColumnKey>? ColumnKeys { get; init; }

    /// <summary>Gets the layout of this sheet; it replaces the call layout completely.</summary>
    public ExcelLayoutOptions? Layout { get; init; }
}
