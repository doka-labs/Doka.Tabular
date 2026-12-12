namespace Doka.Tabular;

/// <summary>Immutable result of an import. Counters count source rows (logical records), not records per row.</summary>
/// <typeparam name="T">The record type; <see cref="TabularRow" /> for a <see cref="RowMap" />.</typeparam>
[PublicAPI]
public sealed class ImportReport<T>
{
    internal ImportReport(
        ImportReportData data,
        IReadOnlyList<T>? items,
        IReadOnlyList<TabularItemLocation<T>>? itemLocations
    )
    {
        Status = data.Status;
        IsComplete = data.IsComplete;
        RowsRead = data.RowsRead;
        RowsImported = data.RowsImported;
        RowsRejected = data.RowsRejected;
        RejectedRecordLocations = data.RejectedRecordLocations;
        RowsSkipped = data.RowsSkipped;
        RowsPendingCommit = data.RowsPendingCommit;
        RowsUncertain = data.RowsUncertain;
        Errors = data.Errors;
        TotalErrorCount = data.TotalErrorCount;
        OmittedErrorCount = data.OmittedErrorCount;
        FatalError = data.FatalError;
        Diagnostics = data.Diagnostics;
        Journal = data.Journal;
        CsvDelimiter = data.CsvDelimiter;

        // WHY: The report is immutable; a list handed out as IReadOnlyList could still be cast back and changed.
        Items = items switch
        {
            null => null,
            List<T> list => list.AsReadOnly(),
            _ => Array.AsReadOnly(items.ToArray()),
        };

        ItemLocations = itemLocations switch
        {
            null => null,
            List<TabularItemLocation<T>> list => list.AsReadOnly(),
            _ => Array.AsReadOnly(itemLocations.ToArray()),
        };
    }

    /// <summary>Gets the overall status.</summary>
    public ReportStatus Status { get; }

    /// <summary>Gets whether all selected source rows were checked; data errors alone do not make it <see langword="false" />.</summary>
    public bool IsComplete { get; }

    /// <summary>Gets the delimited records in the read range, without header and ignored empty rows.</summary>
    public long RowsRead { get; }

    /// <summary>Gets the returned rows without write target, or the confirmed committed rows with EF.</summary>
    public long RowsImported { get; }

    /// <summary>Gets the rows rejected because of their own data errors.</summary>
    public long RowsRejected { get; }

    /// <summary>
    /// Gets the coordinates of the records rejected because of their own data errors or by the write target, an EF
    /// Core target or the writer of a <see cref="TabularBatchDestination" />, when the call requested them. Per table
    /// the records rejected while reading come first, then those the target rejected; an error that ended the run is
    /// not listed.
    /// </summary>
    public IReadOnlyList<TabularRejectedRecord> RejectedRecordLocations { get; }

    /// <summary>Gets existing records skipped by an insert rule; not an error.</summary>
    public long RowsSkipped { get; }

    /// <summary>Gets the rows written in an application transaction whose commit is up to the application.</summary>
    public long RowsPendingCommit { get; }

    /// <summary>Gets the rows whose storage or rollback cannot be determined.</summary>
    public long RowsUncertain { get; }

    /// <summary>Gets the error details, limited by <c>MaxErrorDetails</c>.</summary>
    public IReadOnlyList<TabularError> Errors { get; }

    /// <summary>Gets the number of all errors of all kinds.</summary>
    public long TotalErrorCount { get; }

    /// <summary>Gets the number of errors omitted because of the detail limit.</summary>
    public long OmittedErrorCount { get; }

    /// <summary>Gets the error that ended the run, independent of the detail limit; <see langword="null" /> after a regular end.</summary>
    public TabularError? FatalError { get; }

    /// <summary>Gets correlation data.</summary>
    public TabularReportDiagnostics Diagnostics { get; }

    /// <summary>Gets the journal decision; <see langword="null" /> without import log.</summary>
    public ImportJournalResult? Journal { get; }

    /// <summary>
    /// Gets the field delimiter a CSV import read the records with: the set or default delimiter, or the candidate
    /// detected from <c>DelimiterCandidates</c>. It is <see langword="null" /> for Excel and when the import ended
    /// before the records were opened, for example after a configuration error or an ambiguous delimiter.
    /// </summary>
    public char? CsvDelimiter { get; }

    /// <summary>
    /// Gets the imported records without write target; empty after a strict failure. With EF it is <see langword="null" />
    /// unless requested, then only confirmed committed rows.
    /// </summary>
    public IReadOnlyList<T>? Items { get; }

    /// <summary>
    /// Gets the items of <see cref="Items" /> with the coordinates of their records, in the same order and with the
    /// same instances, when the call requested them; otherwise <see langword="null" />. It is also
    /// <see langword="null" /> where <see cref="Items" /> is, with a batch destination or an EF Core target without
    /// <c>ReturnItems</c>. Unlike <see cref="RejectedRecordLocations" />, each entry carries the item itself.
    /// </summary>
    public IReadOnlyList<TabularItemLocation<T>>? ItemLocations { get; }
}
