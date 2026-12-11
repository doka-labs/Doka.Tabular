namespace Doka.Tabular.Excel;

/// <summary>Setting of the AutoFilter and the frozen header.</summary>
[PublicAPI]
public enum ExcelHeaderFeature
{
    /// <summary>Enabled when a header row and data rows exist.</summary>
    Auto,

    /// <summary>Enabled; requires a header row.</summary>
    Enabled,

    /// <summary>Disabled.</summary>
    Disabled,
}
