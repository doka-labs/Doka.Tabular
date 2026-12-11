namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Log entry of one stored export. File content and records are not stored.</summary>
[PublicAPI]
public sealed class TabularExportLog
{
    // ReSharper disable once UnusedMember.Local
    // WHY: EF Core materializes entities through this constructor.
    private TabularExportLog() { }

    internal TabularExportLog(
        Guid id,
        JournalScope scope,
        string fileName,
        TabularType format,
        Guid operationId,
        DateTimeOffset startedAt
    )
    {
        Id = id;
        Scope = scope;
        FileName = fileName;
        Format = format;
        OperationId = operationId;
        StartedAt = startedAt;
        Status = TabularExportLogStatus.Generating;
    }

    /// <summary>Gets the export identifier.</summary>
    public Guid Id { get; private set; }

    /// <summary>Gets the scope.</summary>
    public JournalScope Scope { get; private set; } = null!;

    /// <summary>Gets the display file name.</summary>
    public string FileName { get; private set; } = string.Empty;

    /// <summary>Gets the format.</summary>
    public TabularType Format { get; private set; }

    /// <summary>Gets the file identifier of the store; set once the store confirmed the file.</summary>
    public Guid? FileId { get; private set; }

    /// <summary>Gets the size of the stored file.</summary>
    public long? ByteSize { get; private set; }

    /// <summary>Gets the SHA-256 hash of the stored file.</summary>
    public Sha256Hash? Hash { get; private set; }

    /// <summary>Gets the operation identifier of the call.</summary>
    public Guid OperationId { get; private set; }

    /// <summary>Gets the start time.</summary>
    public DateTimeOffset StartedAt { get; }

    /// <summary>Gets the end time.</summary>
    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>Gets the duration in milliseconds.</summary>
    public long? DurationMilliseconds { get; private set; }

    /// <summary>Gets the status.</summary>
    public TabularExportLogStatus Status { get; private set; }

    /// <summary>Gets the time the file became ready.</summary>
    public DateTimeOffset? ReadyAt { get; private set; }

    /// <summary>Gets the expiry; at and after this time the export is no longer available.</summary>
    public DateTimeOffset? ExpiresAt { get; private set; }

    /// <summary>Gets the time the file was deleted.</summary>
    public DateTimeOffset? DeletedAt { get; private set; }

    internal void MarkStoring() => Status = TabularExportLogStatus.Storing;

    internal void MarkReady(
        TabularStoredFile file,
        DateTimeOffset now,
        TimeSpan? retention
    )
    {
        Status = TabularExportLogStatus.Ready;
        FileId = file.FileId;
        ByteSize = file.ByteSize;
        Hash = file.Sha256;
        ReadyAt = now;

        // WHY: The retention was checked against the time of the start; the clock moved until Ready, so a retention that
        // ended just before the latest date may now reach beyond it. It then ends at the latest date.
        ExpiresAt = retention is { } duration
            ? duration > DateTimeOffset.MaxValue - now
                ? DateTimeOffset.MaxValue
                : now + duration
            : null;

        CompletedAt = now;
        DurationMilliseconds = (long)(now - StartedAt).TotalMilliseconds;
    }

    internal void MarkEnded(
        ReportStatus status,
        Guid? fileId,
        DateTimeOffset now
    )
    {
        Status = status == ReportStatus.Canceled
            ? TabularExportLogStatus.Canceled
            : TabularExportLogStatus.Failed;

        // WHY: A file the store confirmed stays reachable through the log, even when Ready was never written.
        FileId ??= fileId;

        CompletedAt = now;
        DurationMilliseconds = (long)(now - StartedAt).TotalMilliseconds;
    }

    internal void Expire(
        DateTimeOffset now
    )
    {
        if (ExpiresAt is null
            || ExpiresAt > now)
        {
            ExpiresAt = now;
        }
    }

    internal void MarkDeleted(
        DateTimeOffset now
    )
    {
        Status = TabularExportLogStatus.Deleted;
        DeletedAt = now;
    }
}
