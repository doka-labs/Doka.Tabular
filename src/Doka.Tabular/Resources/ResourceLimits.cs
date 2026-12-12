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

    /// <summary>Gets the configuration error of a temporary-bytes limit set for one call, if any.</summary>
    public static TabularError? CallProblem(
        long? maxTemporaryBytes
    ) => maxTemporaryBytes < 0
        ? TabularError.Configuration("MaxTemporaryBytes must not be negative.")
        : null;

    /// <summary>
    /// Gets the limits of one call: the call can forbid spilling and lower the temporary-bytes limit of the format
    /// instance, but never allow or raise them.
    /// </summary>
    public ResourceLimits ForCall(
        bool? allowSpill,
        long? maxTemporaryBytes
    ) => this with
    {
        AllowSpill = AllowSpill && (allowSpill ?? true),
        MaxTemporaryBytes = (MaxTemporaryBytes, maxTemporaryBytes) switch
        {
            ({ } format, { } call) => Math.Min(format, call),
            (null, var call) => call,
            (var format, null) => format,
        },
    };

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
