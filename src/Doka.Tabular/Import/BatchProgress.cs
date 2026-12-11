namespace Doka.Tabular;

/// <summary>The counters and errors of writing one table through a batch writer.</summary>
internal sealed class BatchProgress
{
    /// <summary>Gets or sets the rows of the table that count as imported.</summary>
    public long Imported { get; set; }

    /// <summary>
    /// Gets or sets the rows of the table written since the last completion, including a batch whose write failed.
    /// </summary>
    public long Open { get; set; }

    private long Uncertain { get; set; }

    public List<TabularError> Errors { get; } = [];

    public List<TabularRejectedRecord> Rejected { get; } = [];

    public TabularError? Fatal { get; set; }

    public bool Canceled { get; set; }

    public bool CommitConfirmed { get; set; }

    private bool PersistenceUncertain { get; set; }

    /// <summary>Gets whether the next batch may be written.</summary>
    public bool Continues => Fatal is null && !Canceled;

    /// <summary>Counts the open rows as uncertain; they may be stored or not.</summary>
    public void OpenUncertain()
    {
        Uncertain += Open;
        Open = 0;
        PersistenceUncertain = true;
    }

    public SinkOutcome<T> Outcome<T>()
    {
        var outcome = new SinkOutcome<T>
        {
            RowsImported = Imported,
            RowsUncertain = Uncertain,
            RowsRejected = Rejected.Count,
            Fatal = Fatal,
            Canceled = Canceled,
            PersistenceUncertain = PersistenceUncertain,
            CommitConfirmed = CommitConfirmed,
        };

        outcome.Errors.AddRange(Errors);
        outcome.RejectedRecords.AddRange(Rejected);

        return outcome;
    }
}
