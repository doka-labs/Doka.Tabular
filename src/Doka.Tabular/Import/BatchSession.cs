namespace Doka.Tabular;

/// <summary>
/// The open rows of one batch writer within one call. All sinks of the writer share it, so that a strict workbook
/// completes or abandons the rows of every sheet once.
/// </summary>
internal sealed class BatchSession
{
    /// <summary>Gets or sets whether rows were written since the last completion or abandonment.</summary>
    public bool Open { get; set; }

    /// <summary>Gets or sets whether a completion or a batch of the writer has an unknown outcome.</summary>
    public bool CommitUnknown { get; set; }

    /// <summary>Gets or sets whether an abandonment failed; its open rows may remain.</summary>
    public bool RollbackUnconfirmed { get; set; }

    /// <summary>Gets whether earlier rows of the writer may remain although the call did not complete them.</summary>
    public bool Uncertain => CommitUnknown || RollbackUnconfirmed;

    public static BatchSession Attach(
        ImportCall call,
        object writer
    )
    {
        if (!call.Shared.TryGetValue(writer, out var existing))
        {
            existing = new BatchSession();
            call.Shared[writer] = existing;
        }

        return (BatchSession)existing;
    }
}
