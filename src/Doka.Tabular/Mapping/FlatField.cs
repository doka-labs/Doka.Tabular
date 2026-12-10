namespace Doka.Tabular;

/// <summary>One leaf column after applying all inclusions: effective index, key, path, and header.</summary>
internal sealed class FlatField
{
    public FlatField(
        TabularPropertyPath path,
        ColumnKey key,
        int index,
        FieldSettings settings,
        FieldCodec codec,
        FieldDirection direction,
        HeaderSpec header
    )
    {
        Path = path;
        Key = key;
        Index = index;
        Settings = settings;
        Codec = codec;
        Direction = direction;
        Header = header;
    }

    public TabularPropertyPath Path { get; }

    public ColumnKey Key { get; }

    public int Index { get; }

    public FieldSettings Settings { get; }

    /// <summary>Gets the typed stages of the field value.</summary>
    public FieldCodec Codec { get; }

    public Type ValueType => Codec.ValueType;

    private FieldDirection Direction { get; }

    public HeaderSpec Header { get; }

    public bool IsImported => Direction is FieldDirection.Both or FieldDirection.ImportOnly;

    public bool IsExported => Direction is FieldDirection.Both or FieldDirection.ExportOnly;
}
