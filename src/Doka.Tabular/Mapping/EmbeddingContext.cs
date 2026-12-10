namespace Doka.Tabular;

internal sealed class EmbeddingContext
{
    private EmbeddingContext(
        int offset,
        IReadOnlyList<ColumnKey> keyPrefixes,
        IReadOnlyList<HeaderPrefix> headerPrefixes,
        bool importOnly,
        IReadOnlyList<(string RelativePath, EmbeddingSettings Settings)> overrides
    )
    {
        Offset = offset;
        KeyPrefixes = keyPrefixes;
        HeaderPrefixes = headerPrefixes;
        ImportOnly = importOnly;
        Overrides = overrides;
    }

    public static EmbeddingContext Root { get; } = new(0, [], [], false, []);

    public int Offset { get; }

    public IReadOnlyList<ColumnKey> KeyPrefixes { get; }

    public IReadOnlyList<HeaderPrefix> HeaderPrefixes { get; }

    public bool ImportOnly { get; }

    /// <summary>Embedding settings of enclosing inclusions with the path of this map relative to each of them.</summary>
    public IReadOnlyList<(string RelativePath, EmbeddingSettings Settings)> Overrides { get; }

    public EmbeddingContext Enter(
        EmbeddingSettings embedding,
        string memberName
    )
    {
        var keyPrefixes = embedding.KeyPrefix is null
            ? KeyPrefixes
            : [.. KeyPrefixes, embedding.KeyPrefix];

        var headerPrefixes = embedding.HeaderPrefix is null && embedding.HeaderPrefixTranslationKey is null
            ? HeaderPrefixes
            : [.. HeaderPrefixes, new HeaderPrefix(embedding.HeaderPrefix, embedding.HeaderPrefixTranslationKey)];

        var overrides = Overrides
            .Select(entry => (Join(entry.RelativePath, memberName), entry.Settings))
            .ToList();

        overrides.Add((string.Empty, embedding));

        return new EmbeddingContext(
            Offset + embedding.StartIndex,
            keyPrefixes,
            headerPrefixes,
            ImportOnly || embedding.IsImportOnly,
            overrides);
    }

    public static string Join(
        string left,
        string right
    ) => left.Length == 0
        ? right
        : $"{left}.{right}";
}
