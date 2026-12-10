namespace Doka.Tabular;

internal sealed class EmbeddingSettings
{
    public int StartIndex { get; set; }

    public ColumnKey? KeyPrefix { get; set; }

    public string? HeaderPrefix { get; set; }

    public string? HeaderPrefixTranslationKey { get; set; }

    public Dictionary<string, ColumnKey> ExportKeys { get; private set; } = new(StringComparer.Ordinal);

    public Dictionary<string, string> Headers { get; private set; } = new(StringComparer.Ordinal);

    public bool IsImportOnly { get; set; }

    public EmbeddingSettings Clone()
    {
        var copy = (EmbeddingSettings)MemberwiseClone();
        copy.ExportKeys = new Dictionary<string, ColumnKey>(ExportKeys, StringComparer.Ordinal);
        copy.Headers = new Dictionary<string, string>(Headers, StringComparer.Ordinal);

        return copy;
    }
}
