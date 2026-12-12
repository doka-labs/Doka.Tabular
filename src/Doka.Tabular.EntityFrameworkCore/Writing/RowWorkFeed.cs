namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>
/// The validated rows of a table as work units of the session, numbered in file order. Only when the call returns
/// items are the items of the passed rows kept, so that the committed ones can be returned, with their source
/// coordinates when the call lists item locations.
/// </summary>
internal sealed class RowWorkFeed<TItem> : IRowWorkFeed
{
    private readonly Func<TItem, IReadOnlyList<object>> _records;
    private readonly IImportRowFeed<TItem> _rows;
    private int _next;

    /// <summary>Creates the work units of a table.</summary>
    /// <param name="rows">The validated rows of the table.</param>
    /// <param name="records">The records one row writes, one per bound target.</param>
    /// <param name="keepsItems">Whether the items of the passed rows are kept for the report.</param>
    /// <param name="keepsLocations">Whether the kept items also keep the coordinates of their records.</param>
    public RowWorkFeed(
        IImportRowFeed<TItem> rows,
        Func<TItem, IReadOnlyList<object>> records,
        bool keepsItems,
        bool keepsLocations
    )
    {
        _rows = rows;
        _records = records;
        Items = keepsItems
            ? []
            : null;

        Locations = keepsItems && keepsLocations
            ? []
            : null;
    }

    /// <summary>Gets the items of the passed rows by position, when they are kept.</summary>
    public List<TItem>? Items { get; }

    /// <summary>Gets the kept items with their source coordinates by position, when the call lists them.</summary>
    public List<TabularItemLocation<TItem>>? Locations { get; }

    public RowWork Current { get; private set; } = null!;

    public bool TracksCommitted => Items is not null;

    public bool ReadFailed => _rows.ReadFailed;

    public bool Canceled => _rows.Canceled;

    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    public async Task<bool> MoveNextAsync()
    {
        if (!await _rows
            .MoveNextAsync()
            .ConfigureAwait(false))
        {
            return false;
        }

        var row = _rows.Current;
        Items?.Add(row.Item);
        Locations?.Add(row.Location);
        Current = new RowWork(
            _next++,
            _records(row.Item),
            new TabularErrorLocation
            {
                RowNumber = row.RowNumber,
                RecordNumber = row.RecordNumber,
                SheetName = row.SheetName,
            },
            new TabularRejectedRecord(row.RecordNumber, row.RowNumber));

        return true;
    }
}
