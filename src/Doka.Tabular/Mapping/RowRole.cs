namespace Doka.Tabular;

internal sealed class RowRole
{
    public RowRole(
        int ordinal,
        MapModel model,
        EmbeddingSettings embedding,
        object identity
    )
    {
        Ordinal = ordinal;
        Model = model;
        Embedding = embedding;
        Identity = identity;
    }

    public int Ordinal { get; }

    public MapModel Model { get; }

    public EmbeddingSettings Embedding { get; }

    /// <summary>Gets the reference object that identifies the role, shared by the typed role handle.</summary>
    public object Identity { get; }
}
