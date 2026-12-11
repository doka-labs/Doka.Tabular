namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Log entry of one journaled import call. Changed only through the journal calls.</summary>
[PublicAPI]
public sealed class TabularImportLog
{
    // ReSharper disable once UnusedMember.Local
    // WHY: EF Core materializes entities through this constructor.
    private TabularImportLog() { }

    internal TabularImportLog(
        Guid id,
        JournalScope scope,
        string? fileName,
        Guid? fileId,
        Guid operationId,
        DateTimeOffset startedAt
    )
    {
        Id = id;
        Scope = scope;
        FileName = fileName;
        FileId = fileId;
        OperationId = operationId;
        StartedAt = startedAt;
        Decision = ImportJournalDecision.Processed;
    }

    /// <summary>Gets the identifier of the entry.</summary>
    public Guid Id { get; private set; }

    /// <summary>Gets the scope.</summary>
    public JournalScope Scope { get; private set; } = null!;

    /// <summary>Gets the display file name.</summary>
    public string? FileName { get; private set; }

    /// <summary>Gets the SHA-256 hash of the complete file; <see langword="null" /> until the file was read completely.</summary>
    public Sha256Hash? Hash { get; private set; }

    /// <summary>Gets the size of the complete file.</summary>
    public long? ByteSize { get; private set; }

    /// <summary>Gets the optional file identifier of the application.</summary>
    public Guid? FileId { get; private set; }

    /// <summary>Gets the operation identifier of the call.</summary>
    public Guid OperationId { get; private set; }

    /// <summary>Gets the start time.</summary>
    public DateTimeOffset StartedAt { get; }

    /// <summary>Gets the end time.</summary>
    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>Gets the duration in milliseconds.</summary>
    public long? DurationMilliseconds { get; private set; }

    /// <summary>Gets the time of a fully successful import.</summary>
    public DateTimeOffset? ImportedAt { get; private set; }

    /// <summary>Gets the report status; <see langword="null" /> as long as the attempt has not ended safely.</summary>
    public ReportStatus? Status { get; private set; }

    /// <summary>Gets the journal decision of the call.</summary>
    public ImportJournalDecision Decision { get; private set; }

    /// <summary>Gets the delimited records.</summary>
    public long RowsRead { get; private set; }

    /// <summary>Gets the committed rows.</summary>
    public long RowsImported { get; private set; }

    /// <summary>Gets the rejected rows.</summary>
    public long RowsRejected { get; private set; }

    /// <summary>Gets the skipped existing records.</summary>
    public long RowsSkipped { get; private set; }

    /// <summary>Gets the rows with uncertain storage.</summary>
    public long RowsUncertain { get; private set; }

    /// <summary>Gets the number of all errors.</summary>
    public long TotalErrorCount { get; private set; }

    /// <summary>Gets the outcome recorded by the application, separate from technical evidence.</summary>
    public ImportResolutionOutcome? ResolutionOutcome { get; private set; }

    /// <summary>Gets the reason of the application's resolution.</summary>
    public string? ResolutionReason { get; private set; }

    /// <summary>Gets the time of the resolution.</summary>
    public DateTimeOffset? ResolvedAt { get; private set; }

    /// <summary>Records hash and size once the file was read completely.</summary>
    internal void Hashed(
        Sha256Hash hash,
        long byteSize
    )
    {
        Hash = hash;
        ByteSize = byteSize;
    }

    internal void Decide(
        ImportJournalDecision decision
    ) => Decision = decision;

    internal void Complete(
        ImportReportData report,
        DateTimeOffset now,
        bool safelyEnded
    )
    {
        CompletedAt = now;
        DurationMilliseconds = (long)(now - StartedAt).TotalMilliseconds;
        Status = safelyEnded
            ? report.Status
            : null;

        ImportedAt = safelyEnded
            && report.Status == ReportStatus.Succeeded
            && Decision == ImportJournalDecision.Processed
                ? now
                : null;

        RowsRead = report.RowsRead;
        RowsImported = report.RowsImported;
        RowsRejected = report.RowsRejected;
        RowsSkipped = report.RowsSkipped;
        RowsUncertain = report.RowsUncertain;
        TotalErrorCount = report.TotalErrorCount;
    }

    /// <summary>
    /// Ends the log of an attempt that never wrote its end, once its outcome is settled by the recovery or the
    /// application; the status stays unknown, since no report of the attempt exists.
    /// </summary>
    internal void EndUnreported(
        DateTimeOffset now
    )
    {
        if (CompletedAt is not null)
        {
            return;
        }

        CompletedAt = now;
        DurationMilliseconds = (long)(now - StartedAt).TotalMilliseconds;
    }

    internal void Resolve(
        ImportResolutionOutcome outcome,
        string reason,
        DateTimeOffset now
    )
    {
        ResolutionOutcome = outcome;
        ResolutionReason = reason;
        ResolvedAt = now;
    }
}
