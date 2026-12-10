namespace Doka.Tabular;

internal sealed record ExportRole(
    MapModel Model,
    EmbeddingSettings? Embedding,
    Func<object, object?> Accessor
);
