namespace Doka.Tabular.Excel;

internal abstract class WorkbookExportSheet
{
    protected WorkbookExportSheet(
        TabularSheetName name,
        ExcelSheetExportOptions options
    )
    {
        Name = name;
        Options = options;
    }

    public TabularSheetName Name { get; }

    protected ExcelSheetExportOptions Options { get; }

    /// <summary>Prepares the plan with the effective settings; returns <see langword="null" /> with errors.</summary>
    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    public abstract PreparedExportSheet? Prepare(
        ExcelWorkbookExportOptions workbook,
        ExcelExportOptions defaults,
        ExcelTableNames tables,
        List<TabularError> errors
    );
}
