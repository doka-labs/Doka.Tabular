namespace Doka.Tabular;

/// <summary>One journaled export; every step is written in its own journal context.</summary>
internal abstract class ExportJournalSession
{
    public abstract Guid ExportId { get; }

    /// <summary>Gets whether the entry of the start is stored, but its journal context could not be released.</summary>
    public bool StartReleaseFailed { get; protected set; }

    public abstract Task MarkStoringAsync(
        CancellationToken cancellationToken
    );

    public abstract Task MarkReadyAsync(
        TabularStoredFile file,
        CancellationToken cancellationToken
    );

    /// <summary>Ends an unsuccessful export; <paramref name="fileId" /> names a file the store confirmed.</summary>
    public abstract Task MarkEndedAsync(
        ReportStatus status,
        Guid? fileId
    );

    public abstract Task<TabularError?> CompleteAsync(
        ExportReport report,
        bool isReadyForDownload
    );
}
