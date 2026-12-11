namespace Doka.Tabular;

/// <summary>Output state of an export to a local path.</summary>
[PublicAPI]
public enum PathOutputState
{
    /// <summary>The new version was not published.</summary>
    NotPublished,

    /// <summary>The new version was published atomically under the target name.</summary>
    Published,

    /// <summary>The outcome of a started replacement cannot be determined.</summary>
    Unknown,
}
