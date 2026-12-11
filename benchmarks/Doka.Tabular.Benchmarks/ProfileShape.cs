namespace Doka.Tabular.Benchmarks;

/// <summary>The kind of data of a profile.</summary>
public enum ProfileShape
{
    /// <summary>Seven columns of common types.</summary>
    Standard,

    /// <summary>Sixteen embedded standard records, 112 columns.</summary>
    Wide,

    /// <summary>The standard columns with a distinct text of random length and characters in every row.</summary>
    Texts,

    /// <summary>Culture-dependent numbers, percent, offsets, durations, flags, and labels.</summary>
    Conversions,
}
