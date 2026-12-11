namespace Doka.Tabular;

/// <summary>
/// The validated rows of one table as a write target receives them, one at a time while the table is read. The two
/// flags tell, once the rows are consumed, how reading ended.
/// </summary>
internal interface IImportRowFeed<TItem>
{
    /// <summary>Gets the row the last successful <see cref="MoveNextAsync" /> returned.</summary>
    ImportedRow<TItem> Current { get; }

    /// <summary>
    /// Gets whether the passed rows are incomplete or invalid: reading aborted, or the second pass of a strict import
    /// found an error that the first pass had not. The target then commits none of its open rows.
    /// </summary>
    bool ReadFailed { get; }

    /// <summary>Gets whether reading ended because the call was canceled.</summary>
    bool Canceled { get; }

    /// <summary>
    /// Reads up to the next valid row; <see langword="false" /> at the end of the rows. Reading converts the records,
    /// so it needs the dynamic code of the map.
    /// </summary>
    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    Task<bool> MoveNextAsync();
}
