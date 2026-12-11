namespace Doka.Tabular;

/// <summary>Reads, converts, and validates one mapped field for one call into a typed slot.</summary>
internal abstract class FieldReader
{
    protected FieldReader(
        FlatField field,
        int columnIndex,
        string? fileHeader
    )
    {
        Field = field;
        ColumnIndex = columnIndex;
        FileHeader = fileHeader;

        // WHY: The trim setting of the column wins; without one, the base type of a custom conversion decides.
        TrimSettings = field.Settings.TrimRuleSettings;
    }

    protected FlatField Field { get; }

    /// <summary>Gets the settings whose trim rule applies to the text of the field.</summary>
    public FieldSettings TrimSettings { get; }

    /// <summary>Gets the source index read by this call; -1 when an optional header is absent.</summary>
    public int ColumnIndex { get; }

    private string? FileHeader { get; }

    /// <summary>
    /// Takes the time zone of each row from the slot of the zone column of the same record, which the record reads
    /// before this field.
    /// </summary>
    /// <param name="zoneSlot">The slot of the zone column.</param>
    /// <param name="zoneSettings">The settings of the zone column.</param>
    public abstract void ReadTimeZoneFrom(
        ValueSlot<string> zoneSlot,
        FieldSettings zoneSettings
    );

    /// <summary>Reads the field into the slot; <see langword="false" /> when an error for the field was recorded.</summary>
    public abstract bool Read(
        SourceRecord record,
        RowContext row,
        ConversionContext context,
        MapModel owner,
        ValueSlot slot
    );

    protected TabularErrorLocation Location(
        RowContext row
    ) => row.Location(
        ColumnIndex >= 0
            ? ColumnIndex
            : null,
        Field.Key,
        Field.Path,
        FileHeader);

    /// <summary>The problem of a cell that no field can read: a rejected formula or an Excel error.</summary>
    protected static string? UnsupportedCell(
        in SourceCell cell,
        FieldSettings settings
    ) => cell switch
    {
        { IsFormula: true } when settings.RejectFormulas => "Formulas are not allowed in this column.",
        { Kind: CellKind.Error } => "The cell contains an Excel error value.",
        { Kind: CellKind.FormulaWithoutResult } => "The formula has no stored result.",
        _ => null,
    };

    /// <summary>
    /// Whether the text is a null marker; a trimmed text is compared with the trimmed marker, so a padded marker the
    /// export wrote reads back as null.
    /// </summary>
    protected static bool IsNullText(
        ReadOnlySpan<char> text,
        FieldSettings settings,
        ConversionContext context,
        bool trims
    )
    {
        if (settings.NullText is { } nullText
            && text.SequenceEqual(Marker(nullText, trims)))
        {
            return true;
        }

        return settings.EmptyTranslationKey is { } key
            && context.Translations is { } translations
            && translations.TryGetValue(key, out var translated)
            && text.SequenceEqual(Marker(translated, trims));
    }

    /// <summary>A null marker as a trimmed text sees it.</summary>
    internal static ReadOnlySpan<char> Marker(
        string marker,
        bool trims
    ) => trims
        ? marker
            .AsSpan()
            .Trim()
        : marker;

    protected static string? RawText(
        in SourceCell cell
    ) => cell.Kind switch
    {
        CellKind.Text or CellKind.Error => cell.Text.ToString(),
        CellKind.Number => cell.Number.ToString("R", CultureInfo.InvariantCulture),
        CellKind.Boolean => cell.Boolean
            ? "TRUE"
            : "FALSE",
        _ => null,
    };
}
