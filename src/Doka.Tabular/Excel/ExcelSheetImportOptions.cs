namespace Doka.Tabular.Excel;

/// <summary>Settings of one sheet of a multi-sheet import.</summary>
[PublicAPI]
public sealed record ExcelSheetImportOptions
{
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

    /// <summary>Gets the source key for duplicate detection without a write target.</summary>
    public TabularSourceKey? SourceKey { get; init; }

    /// <summary>Gets the first worksheet row of the table, starting at 1; for header binding the header row.</summary>
    public int? StartRow { get; init; }

    /// <summary>Gets the last worksheet row read, inclusive.</summary>
    public int? EndRow { get; init; }

    /// <summary>Gets whether only rows visible in the saved workbook are read.</summary>
    public bool? VisibleRowsOnly { get; init; }
}
