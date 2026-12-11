namespace Doka.Tabular;

/// <summary>What a checked table passes to its write target.</summary>
internal enum TableRelease
{
    /// <summary>The target is not called, like a strict import with errors or without valid rows.</summary>
    None,

    /// <summary>The target is called without rows, so that it ends the table as it would with no valid row.</summary>
    Empty,

    /// <summary>The second pass reads the table again and passes the released rows.</summary>
    Rows,
}
