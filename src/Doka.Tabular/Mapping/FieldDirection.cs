namespace Doka.Tabular;

internal enum FieldDirection
{
    Both,
    ImportOnly,
    ExportOnly,

    /// <summary>An export-only field inside an import-only role: neither read nor written.</summary>
    None,
}
