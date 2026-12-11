namespace Doka.Tabular;

/// <summary>How a write target writes one table.</summary>
/// <param name="Strategy">The error strategy of the call.</param>
/// <param name="IsLastTable">Whether no later table shares the transaction of this one.</param>
/// <param name="Progress">The progress of the call, reported after each commit group or batch; may be null.</param>
internal sealed record ImportSinkWrite(
    ImportStrategy Strategy,
    bool IsLastTable,
    ProgressReporter? Progress
);
