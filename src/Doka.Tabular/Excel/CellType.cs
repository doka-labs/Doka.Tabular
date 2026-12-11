namespace Doka.Tabular.Excel;

/// <summary>The stored type of a cell, from its t attribute.</summary>
internal enum CellType
{
    Number,
    Shared,
    Inline,
    Text,
    Boolean,
    Error,
    Date,
}
