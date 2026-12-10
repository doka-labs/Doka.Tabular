using Microsoft.Extensions.Logging;

namespace Doka.Tabular;

/// <summary>Stable event identifiers of Doka.Tabular log events.</summary>
[PublicAPI]
public static class TabularLogEvents
{
    /// <summary>Gets event 1000, once per call before the first read or write.</summary>
    public static EventId OperationStarted { get; } = new(1000, nameof(OperationStarted));

    /// <summary>Gets event 1001, once per call with the report.</summary>
    public static EventId OperationCompleted { get; } = new(1001, nameof(OperationCompleted));

    /// <summary>Gets event 1002 for a technical termination.</summary>
    public static EventId OperationFailed { get; } = new(1002, nameof(OperationFailed));

    /// <summary>Gets event 1200 for an uncertain commit or rollback.</summary>
    public static EventId PersistenceUncertain { get; } = new(1200, nameof(PersistenceUncertain));

    /// <summary>Gets event 1300 when own cleanup failed.</summary>
    public static EventId CleanupFailed { get; } = new(1300, nameof(CleanupFailed));

    /// <summary>Gets event 1400 when a journal state was not written or is uncertain.</summary>
    public static EventId JournalUpdateFailed { get; } = new(1400, nameof(JournalUpdateFailed));

    /// <summary>Gets event 1401 when a completion callback threw or timed out.</summary>
    public static EventId CompletionFailed { get; } = new(1401, nameof(CompletionFailed));
}
