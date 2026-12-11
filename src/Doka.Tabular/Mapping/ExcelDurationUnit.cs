namespace Doka.Tabular;

/// <summary>Unit of a duration stored as an Excel number.</summary>
[PublicAPI]
public enum ExcelDurationUnit
{
    /// <summary>Days; displayed as <c>[h]:mm:ss</c>.</summary>
    Days,

    /// <summary>Hours.</summary>
    Hours,

    /// <summary>Minutes.</summary>
    Minutes,

    /// <summary>Seconds.</summary>
    Seconds,

    /// <summary>Milliseconds.</summary>
    Milliseconds,

    /// <summary>Ticks of 100 nanoseconds.</summary>
    Ticks,
}
