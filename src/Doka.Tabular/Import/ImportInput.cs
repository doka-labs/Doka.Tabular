namespace Doka.Tabular;

/// <summary>Input of an import: a caller-owned stream or a local path opened by the library.</summary>
internal sealed record ImportInput(
    Stream? Stream,
    string? Path
)
{
    /// <summary>
    /// The configuration error of a stream that cannot be read; it is known before the input, a journal, or the
    /// target is touched.
    /// </summary>
    public TabularError? Problem => Stream is { CanRead: false }
        ? TabularError.Configuration("The input stream is not readable.")
        : null;
}
