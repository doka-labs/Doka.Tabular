namespace Doka.Tabular;

/// <summary>Output state of an export to a caller-owned stream.</summary>
[PublicAPI]
public enum StreamOutputState
{
    /// <summary>No byte of this call reached the stream.</summary>
    NotWritten,

    /// <summary>Some bytes were written; the content may be incomplete.</summary>
    Partial,

    /// <summary>The library completed its own stream operations.</summary>
    Complete,

    /// <summary>The outcome of a write cannot be determined.</summary>
    Unknown,
}
