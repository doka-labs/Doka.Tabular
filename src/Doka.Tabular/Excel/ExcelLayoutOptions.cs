namespace Doka.Tabular.Excel;

/// <summary>Layout of an exported sheet. A sheet layout replaces the call layout completely.</summary>
[PublicAPI]
public sealed record ExcelLayoutOptions
{
    /// <summary>Gets the first row, starting at 1; the default is 1.</summary>
    public int StartRow { get; init; } = 1;

    /// <summary>Gets the first column, starting at 1; the default is 1.</summary>
    public int StartColumn { get; init; } = 1;

    /// <summary>Gets range or table mode; the default is <see cref="ExcelLayoutMode.Range" />.</summary>
    public ExcelLayoutMode Mode { get; init; } = ExcelLayoutMode.Range;

    /// <summary>Gets the table name; only in table mode. <see langword="null" /> assigns <c>TabularExport</c>, <c>TabularExport_2</c>, and so on.</summary>
    public ExcelTableName? TableName { get; init; }

    /// <summary>Gets the table style; only in table mode. The default is <see cref="ExcelTableStyle.Medium2" />.</summary>
    public ExcelTableStyle? TableStyle { get; init; }

    /// <summary>Gets whether table rows are banded; only in table mode. The default is <see langword="true" />.</summary>
    public bool? BandedRows { get; init; }

    /// <summary>Gets the AutoFilter setting; the default is <see cref="ExcelHeaderFeature.Auto" />.</summary>
    public ExcelHeaderFeature Filter { get; init; } = ExcelHeaderFeature.Auto;

    /// <summary>Gets the frozen header setting; the default is <see cref="ExcelHeaderFeature.Auto" />.</summary>
    public ExcelHeaderFeature FreezeHeader { get; init; } = ExcelHeaderFeature.Auto;

    /// <summary>Gets the number of additionally frozen leading output columns; the default is 0.</summary>
    public int FrozenColumns { get; init; }

    /// <summary>Gets the upper bound of estimated widths in characters, at most 255; the default is 60.</summary>
    public double MaximumAutoWidth { get; init; } = 60;

    /// <summary>Gets the header height in points; <see langword="null" /> uses the Excel default height.</summary>
    public double? HeaderHeight { get; init; }

    /// <summary>Gets the header fill color.</summary>
    public ExcelColor? HeaderFill { get; init; }

    /// <summary>Gets the header font color.</summary>
    public ExcelColor? HeaderFontColor { get; init; }

    /// <summary>Gets whether the header font is bold.</summary>
    public bool? HeaderBold { get; init; }

    /// <summary>Gets the vertical alignment of the header.</summary>
    public ExcelVerticalAlignment? HeaderVerticalAlignment { get; init; }

    /// <summary>Gets per-column settings, resolved against the effective export keys.</summary>
    public IReadOnlyDictionary<ColumnKey, ExcelColumnLayout>? Columns { get; init; }
}
