namespace Doka.Tabular;

internal sealed class ComposePart
{
    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    public ComposePart(
        int index,
        ColumnKey key,
        ValueKind kind,
        FieldSettings settings
    )
    {
        Index = index;
        Key = key;
        Kind = kind;
        Settings = settings;
        Codec = FieldCodec.Create(kind.Type, settings.Conversion);
    }

    public int Index { get; }

    public ColumnKey Key { get; }

    public ValueKind Kind { get; }

    public FieldSettings Settings { get; }

    public FieldCodec Codec { get; }
}
