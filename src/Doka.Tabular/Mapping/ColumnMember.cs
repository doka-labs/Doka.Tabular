using System.Reflection;

namespace Doka.Tabular;

internal sealed class ColumnMember : MapMember
{
    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    public ColumnMember(
        PropertyInfo property,
        ValueKind kind,
        int index,
        ColumnKey key,
        FieldSettings settings
    ) : base(property, kind)
    {
        Index = index;
        Key = key;
        Settings = settings;
        Codec = FieldCodec.Create(kind.Type, settings.Conversion);
    }

    public int Index { get; }

    public ColumnKey Key { get; }

    public FieldSettings Settings { get; }

    public FieldCodec Codec { get; }
}
