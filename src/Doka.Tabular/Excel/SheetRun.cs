namespace Doka.Tabular.Excel;

/// <summary>Read result of one sheet; writes and the sheet report are produced from it.</summary>
internal abstract class SheetRun
{
    /// <summary>Gets the counters of reading the sheet so far; a sheet read while it is written counts during the write.</summary>
    public abstract TableCounts Counts { get; }

    /// <summary>
    /// Gets the outcome of the last write, also when reading the sheet failed during the write and the write method
    /// rethrew that failure; <see langword="null" /> before a write or without target.
    /// </summary>
    public abstract SinkCounts? Written { get; }

    /// <summary>
    /// Writes the sheet. A failure of reading during the write is rethrown after the target has ended the sheet and
    /// its outcome is in <see cref="Written" />.
    /// </summary>
    [RequiresDynamicCode(
        "Tabular compiles typed accessors and closes generic types over the mapped types at run time.")]
    [RequiresUnreferencedCode("Tabular binds the properties and constructors of the mapped types by reflection.")]
    public abstract Task<SinkCounts?> WriteAsync(
        ImportSinkWrite write,
        ErrorCollector errors,
        CancellationToken cancellationToken
    );

    public abstract Task<SinkCounts?> AbandonAsync(
        ErrorCollector errors
    );

    public abstract object Report(
        ReportStatus status,
        SinkCounts? written,
        bool releaseItems,
        TabularReportDiagnostics diagnostics
    );
}
