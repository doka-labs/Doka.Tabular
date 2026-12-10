namespace Doka.Tabular;

internal sealed record ShapeRole(
    MapModel Model,
    EmbeddingSettings? Embedding,
    object? Identity = null
);
