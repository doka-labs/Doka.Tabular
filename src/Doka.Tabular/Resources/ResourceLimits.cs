namespace Doka.Tabular;

/// <summary>Resolved resource limits of a format instance; budgets apply per call.</summary>
internal sealed record ResourceLimits(
    long ImportBufferBytes,
    long OutputBufferBytes,
    bool AllowSpill,
    string TemporaryDirectory,
    long? MaxTemporaryBytes,
    long? MaxInputBytes,
    long? MaxFieldCharacters,
    long? MaxExpandedBytes
)
{
    public const long DefaultBufferBytes = 16L * 1024 * 1024;

    public const long DefaultMaxExpandedBytes = 1L * 1024 * 1024 * 1024;

    public IEnumerable<string> Problems()
    {
        if (ImportBufferBytes < 0
            || OutputBufferBytes < 0)
        {
            yield return "Buffer sizes must not be negative.";
        }

        if (MaxTemporaryBytes < 0
            || MaxInputBytes < 0
            || MaxFieldCharacters < 0
            || MaxExpandedBytes < 0)
        {
            yield return "Limits must not be negative.";
        }

        if (TemporaryDirectory.Length == 0)
        {
            yield return "The temporary directory must not be empty.";
        }
    }
}
