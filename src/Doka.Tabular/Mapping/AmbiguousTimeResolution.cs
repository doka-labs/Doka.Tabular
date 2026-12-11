namespace Doka.Tabular;

/// <summary>Resolution of a local time that occurs twice when clocks are turned back.</summary>
[PublicAPI]
public enum AmbiguousTimeResolution
{
    /// <summary>Use the earlier occurrence.</summary>
    Earlier,

    /// <summary>Use the later occurrence.</summary>
    Later,
}
