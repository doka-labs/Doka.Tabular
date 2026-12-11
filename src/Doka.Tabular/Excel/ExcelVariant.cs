namespace Doka.Tabular.Excel;

/// <summary>Expected Excel variant of an import.</summary>
[PublicAPI]
public enum ExcelVariant
{
    /// <summary>XLSX Transitional or XLSX Strict.</summary>
    Xlsx,

    /// <summary>XLSM; macros are neither run nor taken over.</summary>
    Xlsm,
}
