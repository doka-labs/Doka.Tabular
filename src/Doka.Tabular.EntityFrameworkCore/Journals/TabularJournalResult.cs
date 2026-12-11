namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Result of a standalone journal call.</summary>
[PublicAPI]
public class TabularJournalResult
{
    internal TabularJournalResult(
        JournalCallStatus status,
        TabularError? error,
        long count = 0
    )
    {
        Status = status;
        Error = error;
        Count = count;
    }

    /// <summary>Gets the call status.</summary>
    public JournalCallStatus Status { get; }

    /// <summary>Gets the error of a failed or conflicting call.</summary>
    public TabularError? Error { get; }

    /// <summary>Gets the number of processed entries of a delete call.</summary>
    public long Count { get; }
}
