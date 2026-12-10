namespace Doka.Tabular;

/// <summary>One output column of a call.</summary>
internal sealed class ExportColumn
{
    public ExportColumn(
        int position,
        FlatField? field,
        ExportRole? role,
        ValueConverter? converter,
        string? header,
        FieldFormatter? formatter
    )
    {
        Position = position;
        Field = field;
        Role = role;
        Converter = converter;
        Header = header;
        Formatter = formatter;
    }

    /// <summary>Gets the typed formatter of the field; <see langword="null" /> for a gap.</summary>
    public FieldFormatter? Formatter { get; }

    /// <summary>Gets the zero-based output position.</summary>
    public int Position { get; }

    /// <summary>Gets the field; <see langword="null" /> for a gap of the full positional export.</summary>
    public FlatField? Field { get; }

    public ExportRole? Role { get; }

    public ValueConverter? Converter { get; }

    public string? Header { get; }

    public bool IsGap => Field is null;
}
