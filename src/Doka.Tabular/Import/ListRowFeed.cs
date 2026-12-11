namespace Doka.Tabular;

/// <summary>
/// The rows of a table that was read into memory before writing, or of a table that releases no row, with the end of
/// reading the write target is told.
/// </summary>
internal sealed class ListRowFeed<TItem> : IImportRowFeed<TItem>
{
    private readonly IReadOnlyList<ImportedRow<TItem>> _rows;
    private int _next;

    /// <summary>Creates the feed of rows read before writing.</summary>
    /// <param name="rows">The released rows in file order.</param>
    /// <param name="readFailed">Whether the target must treat the table as aborted.</param>
    public ListRowFeed(
        IReadOnlyList<ImportedRow<TItem>> rows,
        bool readFailed
    )
    {
        _rows = rows;
        ReadFailed = readFailed;
    }

    public bool ReadFailed { get; }

    public bool Canceled => false;

    public ImportedRow<TItem> Current { get; private set; } = null!;

    // WHY: The interface marks reading the rows; a list of rows read before writing needs no dynamic code itself.
    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    public Task<bool> MoveNextAsync()
    {
        if (_next == _rows.Count)
        {
            return Task.FromResult(false);
        }

        Current = _rows[_next++];

        return Task.FromResult(true);
    }
}
