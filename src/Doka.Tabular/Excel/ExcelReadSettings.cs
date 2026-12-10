namespace Doka.Tabular.Excel;

internal sealed record ExcelReadSettings(
    int StartRow,
    int? EndRow,
    bool VisibleRowsOnly,
    bool EmitHeaderRow
)
{
    /// <summary>
    /// Whether a read range lies within a worksheet: the start row lies between 1 and the last worksheet row, and an
    /// end row neither precedes it nor lies after the last worksheet row.
    /// </summary>
    /// <param name="startRow">The first row read, starting at 1.</param>
    /// <param name="endRow">The last row read, inclusive; <see langword="null" /> reads to the last row.</param>
    /// <returns>Whether the range is valid.</returns>
    public static bool IsWithinSheet(
        int startRow,
        int? endRow
    ) => startRow is >= 1 and <= ExcelWorkbookWriter.MaxRows
        && (endRow is not { } end || (end >= startRow && end <= ExcelWorkbookWriter.MaxRows));
}
