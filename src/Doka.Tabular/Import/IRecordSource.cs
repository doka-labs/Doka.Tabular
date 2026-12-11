namespace Doka.Tabular;

/// <summary>Forward-only reader of the records of one table (CSV file or worksheet).</summary>
internal interface IRecordSource
{
    /// <summary>Gets the worksheet, for error locations; <see langword="null" /> for CSV.</summary>
    TabularSheetName? SheetName { get; }

    /// <summary>Gets the field delimiter the records are read with; <see langword="null" /> for a worksheet.</summary>
    char? Delimiter { get; }

    /// <summary>Gets whether missing positions are structural errors (CSV) or empty cells (Excel).</summary>
    bool MissingIsStructural { get; }

    // WHY: ValueTask; called once per record. FormatImportBenchmarks csv-medium (100,000 rows) allocated 35,466 KB with
    // Task vs 25,308 KB with ValueTask for this contract (2026-12-10, BenchmarkDotNet 0.15.8 ShortRun, .NET 10.0.16).
    ValueTask<RecordReadResult> ReadAsync(
        CancellationToken cancellationToken
    );
}
