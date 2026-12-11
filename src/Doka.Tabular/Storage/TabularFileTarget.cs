namespace Doka.Tabular;

/// <summary>Export target that stores the finished file through an <see cref="ITabularFileStore" />.</summary>
[PublicAPI]
public sealed class TabularFileTarget
{
    private TabularFileTarget(
        ITabularFileStore store,
        string fileName,
        TimeSpan? retention,
        IExportJournalHook? journal
    )
    {
        Store = store;
        FileName = fileName;
        Retention = retention;
        Journal = journal;
    }

    internal ITabularFileStore Store { get; }

    internal string FileName { get; }

    internal TimeSpan? Retention { get; }

    internal IExportJournalHook? Journal { get; }

    /// <summary>Creates a target for a storage adapter.</summary>
    /// <param name="store">The storage adapter.</param>
    /// <param name="fileName">The display file name, at most 256 characters.</param>
    /// <returns>The target.</returns>
    public static TabularFileTarget To(
        ITabularFileStore store,
        string fileName
    )
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentException.ThrowIfNullOrEmpty(fileName);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(fileName.Length, 256, nameof(fileName));

        return new TabularFileTarget(store, fileName, null, null);
    }

    /// <summary>Sets a retention: on <c>Ready</c> the export expires after <paramref name="duration" />; requires an export log.</summary>
    /// <param name="duration">A positive duration.</param>
    /// <returns>A new target.</returns>
    public TabularFileTarget WithRetention(
        TimeSpan duration
    )
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(duration, TimeSpan.Zero);

        return new TabularFileTarget(Store, FileName, duration, Journal);
    }

    internal TabularFileTarget WithJournal(
        IExportJournalHook journal
    ) => new(Store, FileName, Retention, journal);
}
