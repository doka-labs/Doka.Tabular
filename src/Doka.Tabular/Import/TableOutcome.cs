namespace Doka.Tabular;

/// <summary>Result of reading and checking one table.</summary>
internal sealed class TableOutcome<TItem> : IReadCounts
{
    private readonly List<TabularRejectedRecord>? _rejections;

    /// <summary>Creates the outcome of one table.</summary>
    /// <param name="includeRejectedRecordLocations">Whether to keep the coordinates of every rejected record.</param>
    public TableOutcome(
        bool includeRejectedRecordLocations
    )
    {
        _rejections = includeRejectedRecordLocations
            ? []
            : null;
    }

    public List<ImportedRow<TItem>> Valid { get; } = [];

    /// <summary>Gets the progress of the call, which every record of a pass counts on; <see langword="null" /> without.</summary>
    public ProgressReporter? Progress { get; init; }

    public IReadOnlyList<TabularRejectedRecord> RejectedRecordLocations => _rejections is null
        ? []
        : _rejections.AsReadOnly();

    public bool Aborted { get; set; }

    public bool Canceled { get; set; }

    public bool HadDataErrors { get; set; }

    /// <summary>Gets or sets whether the header did not match, so that no data row was processed.</summary>
    public bool SchemaFailed { get; set; }

    public long RowsRead { get; set; }

    public long RowsRejected { get; private set; }

    public void Reject(
        long recordNumber,
        long? rowNumber
    )
    {
        RowsRejected++;
        _rejections?.Add(new TabularRejectedRecord(recordNumber, rowNumber));
    }

    /// <summary>Lists records the write target rejected; they are counted by the write outcome, not here.</summary>
    public void ListRejected(
        IReadOnlyList<TabularRejectedRecord> records
    ) => _rejections?.AddRange(records);
}
