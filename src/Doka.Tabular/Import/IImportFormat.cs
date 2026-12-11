namespace Doka.Tabular;

/// <summary>Format-specific part of a single-table import.</summary>
internal interface IImportFormat
{
    bool NeedsSeekableInput { get; }

    /// <summary>Gets whether the records are read in input order, so that the read position tells how far reading got.</summary>
    bool ReadsInOrder { get; }

    /// <summary>
    /// Gets the format that opens the input again for the second pass of a table, with the dialect the first pass
    /// read it with, so that nothing the first pass decided from the content is decided again.
    /// </summary>
    /// <param name="first">The record source of the first pass.</param>
    IImportFormat ForSecondPass(
        IRecordSource first
    );

    /// <summary>Checks the content signature and creates the record source; returns an error before the first data row.</summary>

    // WHY: ValueTask; called once per record. FormatImportBenchmarks csv-medium (100,000 rows) allocated 35,466 KB with
    // Task vs 25,308 KB with ValueTask for this contract (2026-12-10, BenchmarkDotNet 0.15.8 ShortRun, .NET 10.0.16).
    ValueTask<(IRecordSource? Source, TabularError? Error, IAsyncDisposable? Owned)> OpenAsync(
        PreparedInput input,
        ConversionContext context,
        CancellationToken cancellationToken
    );
}
