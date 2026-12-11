namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Settings of the import log of one destination view.</summary>
[PublicAPI]
public sealed record TabularImportLogOptions
{
    /// <summary>Gets the business scope; required.</summary>
    public required JournalScope Scope { get; init; }

    /// <summary>Gets the display file name, at most 256 characters.</summary>
    public string? FileName { get; init; }

    /// <summary>Gets an optional file identifier of the application.</summary>
    public Guid? FileId { get; init; }

    /// <summary>Gets the behavior for an already imported file; the default is <see cref="ImportDuplicateBehavior.Skip" />.</summary>
    public ImportDuplicateBehavior DuplicateBehavior { get; init; } = ImportDuplicateBehavior.Skip;

    /// <summary>Gets the completion function, awaited once per started journal operation before the call returns.</summary>
    public Func<TabularImportCompleted, CancellationToken, Task>? OnCompletedAsync { get; init; }

    /// <summary>
    /// Gets the time after which the token of the completion function is canceled; the default is 30 seconds, positive
    /// and at most about 49 days. The call still awaits the function, so it never outlives the call; exceeding the time
    /// is a technical error.
    /// </summary>
    public TimeSpan CompletionTimeout { get; init; } = TimeSpan.FromSeconds(30);
}
