namespace Doka.Tabular;

/// <summary>Journal decision of an import.</summary>
[PublicAPI]
public enum ImportJournalDecision
{
    /// <summary>The file was processed.</summary>
    Processed,

    /// <summary>The file was already imported and skipped.</summary>
    Skipped,

    /// <summary>The file was already imported and rejected as duplicate.</summary>
    RejectedDuplicate,

    /// <summary>The same import is currently running.</summary>
    Running,
}
