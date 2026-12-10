namespace Doka.Tabular.Benchmarks;

/// <summary>The formats a profile runs with; buffers below the file size make import and export spill to disk.</summary>
public sealed record ProfileFormats(
    CsvFormat Csv,
    ExcelFormat Excel
)
{
    public static ProfileFormats Default { get; } = new(
        new CsvFormat(new CsvFormatOptions()),
        new ExcelFormat(new ExcelFormatOptions()));
}
