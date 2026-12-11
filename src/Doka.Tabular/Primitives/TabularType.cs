namespace Doka.Tabular;

/// <summary>File format chosen per call at the common entry point.</summary>
[PublicAPI]
public enum TabularType
{
    /// <summary>CSV.</summary>
    Csv,

    /// <summary>Excel workbook (XLSX).</summary>
    Excel,
}
