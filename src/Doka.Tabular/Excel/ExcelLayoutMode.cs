namespace Doka.Tabular.Excel;

/// <summary>Range or table object.</summary>
[PublicAPI]
public enum ExcelLayoutMode
{
    /// <summary>A plain cell range.</summary>
    Range,

    /// <summary>An Excel table object; requires a header row.</summary>
    Table,
}
