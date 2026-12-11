namespace Doka.Tabular.EntityFrameworkCore;

/// <summary>Export log for stored exports.</summary>
[PublicAPI]
public static class TabularFileTargetExtensions
{
    /// <summary>Returns a target that records the stored export in <paramref name="journal" />.</summary>
    /// <param name="target">The storage target.</param>
    /// <param name="journal">The journal.</param>
    /// <param name="options">Scope and completion function.</param>
    /// <returns>The new target.</returns>
    public static TabularFileTarget WithExportLog(
        this TabularFileTarget target,
        TabularJournal journal,
        TabularExportLogOptions options
    )
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(journal);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(options.Scope);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.CompletionTimeout, TimeSpan.Zero, nameof(options));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            options.CompletionTimeout,
            CompletionRunner.MaxTimeout,
            nameof(options));

        return target.WithJournal(new ExportJournalHook(journal, options));
    }
}
