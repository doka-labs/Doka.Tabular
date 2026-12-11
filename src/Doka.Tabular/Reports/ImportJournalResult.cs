namespace Doka.Tabular;

/// <summary>Journal outcome of an import with import log.</summary>
[PublicAPI]
public sealed class ImportJournalResult
{
    internal ImportJournalResult(
        Guid entryId,
        ImportJournalDecision decision,
        Guid? existingImportId
    )
    {
        EntryId = entryId;
        Decision = decision;
        ExistingImportId = existingImportId;
    }

    /// <summary>Gets the log entry of this call.</summary>
    public Guid EntryId { get; }

    /// <summary>Gets the decision.</summary>
    public ImportJournalDecision Decision { get; }

    /// <summary>Gets the existing import for a duplicate decision.</summary>
    public Guid? ExistingImportId { get; }
}
