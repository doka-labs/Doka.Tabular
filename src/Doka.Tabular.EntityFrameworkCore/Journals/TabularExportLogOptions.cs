namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Settings of the export log of one stored export target.</summary>
[PublicAPI]
public sealed record TabularExportLogOptions
{
    /// <summary>Gets the business scope; required.</summary>
    public required JournalScope Scope { get; init; }

    /// <summary>Gets the completion function, awaited once per started journal operation before the call returns.</summary>
    public Func<TabularExportCompleted, CancellationToken, Task>? OnCompletedAsync { get; init; }

    /// <summary>
    /// Gets the time after which the token of the completion function is canceled; the default is 30 seconds, positive
    /// and at most about 49 days. The call still awaits the function, so it never outlives the call; exceeding the time
    /// is a technical error.
    /// </summary>
    public TimeSpan CompletionTimeout { get; init; } = TimeSpan.FromSeconds(30);
}
