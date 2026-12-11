namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>The rows of one table as the session writes them, one at a time while the table is read.</summary>
internal interface IRowWorkFeed
{
    /// <summary>Gets the row the last successful <see cref="MoveNextAsync" /> returned.</summary>
    RowWork Current { get; }

    /// <summary>Gets whether the session records the positions of the committed rows, for returned items.</summary>
    bool TracksCommitted { get; }

    /// <summary>Gets whether reading failed, so that the open rows of the table must not be committed.</summary>
    bool ReadFailed { get; }

    /// <summary>Gets whether reading ended because the call was canceled.</summary>
    bool Canceled { get; }

    /// <summary>Reads up to the next valid row; <see langword="false" /> at the end of the rows.</summary>
    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    Task<bool> MoveNextAsync();
}
