namespace Doka.Tabular.Excel;

internal abstract class WorkbookImportSheet
{
    protected WorkbookImportSheet(
        object handle,
        TabularSheetName name,
        ExcelSheetImportOptions options
    )
    {
        Handle = handle;
        Name = name;
        Options = options;
    }

    /// <summary>Gets the typed handle that the builder returned for this sheet.</summary>
    public object Handle { get; }

    public TabularSheetName Name { get; }

    protected ExcelSheetImportOptions Options { get; }

    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    public abstract PreparedImportSheet Prepare(
        ExcelWorkbookImportOptions workbook,
        ExcelImportOptions defaults,
        ImportCall call,
        List<TabularError> errors
    );
}
