namespace Doka.Tabular;

/// <summary>Outcome of writing rows to a target.</summary>
internal sealed class SinkOutcome<TItem>
{
    public long RowsImported { get; init; }

    public long RowsPendingCommit { get; init; }

    public long RowsSkipped { get; init; }

    public long RowsUncertain { get; init; }

    public long RowsRejected { get; init; }

    public List<TabularError> Errors { get; } = [];

    /// <summary>Gets the coordinates of the rows the write target rejected.</summary>
    public List<TabularRejectedRecord> RejectedRecords { get; } = [];

    public TabularError? Fatal { get; init; }

    public bool Canceled { get; init; }

    public List<TItem>? Items { get; set; }

    /// <summary>Gets or sets the items with their source coordinates, when the call requested them with the items.</summary>
    public List<TabularItemLocation<TItem>>? ItemLocations { get; set; }

    public bool PersistenceUncertain { get; init; }

    /// <summary>Gets whether the commit of the written rows succeeded, also when an error followed it.</summary>
    public bool CommitConfirmed { get; init; }

    /// <summary>
    /// Gets whether a rollback also removed the pending rows of earlier tables in the same transaction group.
    /// </summary>
    public bool ScopeRolledBack { get; init; }
}
