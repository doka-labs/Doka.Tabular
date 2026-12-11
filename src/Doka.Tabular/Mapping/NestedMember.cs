using System.Reflection;

namespace Doka.Tabular;

internal sealed class NestedMember : MapMember
{
    public NestedMember(
        PropertyInfo property,
        ValueKind kind,
        MapModel map,
        EmbeddingSettings embedding,
        bool isNullable
    ) : base(property, kind)
    {
        Map = map;
        Embedding = embedding;
        IsNullable = isNullable;
    }

    public MapModel Map { get; }

    public EmbeddingSettings Embedding { get; }

    public bool IsNullable { get; }
}
