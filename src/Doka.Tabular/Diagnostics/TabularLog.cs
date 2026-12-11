using Microsoft.Extensions.Logging;

namespace Doka.Tabular;

internal static partial class TabularLog
{
    [LoggerMessage(
        EventId = 1000,
        EventName = "OperationStarted",
        Level = LogLevel.Debug,
        Message = "Tabular {Direction} {Format} started (operation {OperationId})")]
    public static partial void OperationStarted(
        ILogger logger,
        Guid operationId,
        string direction,
        string format
    );

    [LoggerMessage(
        EventId = 1001,
        EventName = "OperationCompleted",
        Message =
            "Tabular {Direction} {Format} completed with {Status} in {DurationMilliseconds} ms (operation {OperationId}, complete {IsComplete}, errors {TotalErrorCount}, omitted {OmittedErrorCount}, read {RowsRead}, imported {RowsImported}, rejected {RowsRejected}, skipped {RowsSkipped}, pending {RowsPendingCommit}, uncertain {RowsUncertain}, written {RowsWritten})")]
    public static partial void OperationCompleted(
        ILogger logger,
        LogLevel level,
        Guid operationId,
        string direction,
        string format,
        ReportStatus status,
        long durationMilliseconds,
        bool isComplete,
        long totalErrorCount,
        long omittedErrorCount,
        long rowsRead,
        long rowsImported,
        long rowsRejected,
        long rowsSkipped,
        long rowsPendingCommit,
        long rowsUncertain,
        long rowsWritten
    );

    [LoggerMessage(
        EventId = 1002,
        EventName = "OperationFailed",
        Level = LogLevel.Error,
        Message = "Tabular {Direction} {Format} failed technically with {Code} ({Kind}) (operation {OperationId})")]
    public static partial void OperationFailed(
        ILogger logger,
        Guid operationId,
        string direction,
        string format,
        TabularErrorCode code,
        TabularErrorKind kind
    );

    [LoggerMessage(
        EventId = 1200,
        EventName = "PersistenceUncertain",
        Level = LogLevel.Error,
        Message = "Tabular {Direction} {Format}: commit or rollback is uncertain (operation {OperationId})")]
    public static partial void PersistenceUncertain(
        ILogger logger,
        Guid operationId,
        string direction,
        string format
    );

    [LoggerMessage(
        EventId = 1300,
        EventName = "CleanupFailed",
        Level = LogLevel.Error,
        Message = "Tabular {Direction} {Format}: own cleanup failed (operation {OperationId})")]
    public static partial void CleanupFailed(
        ILogger logger,
        Guid operationId,
        string direction,
        string format
    );

    [LoggerMessage(
        EventId = 1400,
        EventName = "JournalUpdateFailed",
        Level = LogLevel.Error,
        Message = "Tabular {Direction} {Format}: journal state was not written (operation {OperationId})")]
    public static partial void JournalUpdateFailed(
        ILogger logger,
        Guid operationId,
        string direction,
        string format
    );

    [LoggerMessage(
        EventId = 1401,
        EventName = "CompletionFailed",
        Level = LogLevel.Error,
        Message = "Tabular {Direction} {Format}: completion callback failed (operation {OperationId})")]
    public static partial void CompletionFailed(
        ILogger logger,
        Guid operationId,
        string direction,
        string format
    );
}
