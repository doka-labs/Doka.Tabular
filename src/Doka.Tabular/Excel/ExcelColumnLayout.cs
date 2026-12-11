namespace Doka.Tabular.Excel;

/// <summary>Layout of one exported column, addressed by its effective export key.</summary>
[PublicAPI]
public sealed record ExcelColumnLayout
{
    /// <summary>Gets the width in characters; it takes precedence over the estimate.</summary>
    public double? Width { get; init; }

    /// <summary>Gets the horizontal alignment; the default follows the cell type.</summary>
    public ExcelHorizontalAlignment? HorizontalAlignment { get; init; }
}
