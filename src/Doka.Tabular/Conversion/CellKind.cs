namespace Doka.Tabular;

internal enum CellKind
{
    /// <summary>The position does not exist in the record (CSV) or the cell element is absent (Excel).</summary>
    Missing,

    /// <summary>An Excel cell without value and without formula.</summary>
    Empty,

    Text,

    Number,

    Boolean,

    /// <summary>An Excel error value such as <c>#DIV/0!</c>.</summary>
    Error,

    /// <summary>An Excel formula without a stored result.</summary>
    FormulaWithoutResult,
}
