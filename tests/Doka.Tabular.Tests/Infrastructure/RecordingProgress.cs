namespace Doka.Tabular.Tests.Infrastructure;

/// <summary>
/// A progress that keeps every report in the order the call made it, on the thread of the call, unlike
/// <see cref="Progress{T}" />, which posts to a captured context; an optional action runs on each report and may throw
/// or cancel.
/// </summary>
internal sealed class RecordingProgress : IProgress<TabularProgress>
{
    /// <summary>Gets the reports in order.</summary>
    public List<TabularProgress> Reports { get; } = [];

    /// <summary>Gets the action that runs on each report after it was kept.</summary>
    public Action<TabularProgress>? OnReport { get; init; }

    public void Report(
        TabularProgress value
    )
    {
        Reports.Add(value);
        OnReport?.Invoke(value);
    }

    /// <summary>Returns the phase of every report in order.</summary>
    public List<TabularProgressPhase> Phases() => Reports
        .Select(report => report.Phase)
        .ToList();

    /// <summary>Returns the last report, which a finished call makes with <see cref="TabularProgressPhase.Completed" />.</summary>
    public TabularProgress Last() => Reports[^1];
}
