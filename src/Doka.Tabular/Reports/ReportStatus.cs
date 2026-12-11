namespace Doka.Tabular;

/// <summary>Overall result of an import or export.</summary>
[PublicAPI]
public enum ReportStatus
{
    /// <summary>Completed without errors; in an application transaction storage may still be pending.</summary>
    Succeeded,

    /// <summary>An explicit partial import or independent sheets ended regularly with data errors.</summary>
    CompletedWithErrors,

    /// <summary>A strict import was discarded or a non-recoverable error occurred.</summary>
    Failed,

    /// <summary>The cancellation token ended the run before completion; not a data error.</summary>
    Canceled,

    /// <summary>A sheet of a multi-sheet call was not started.</summary>
    NotStarted,
}
