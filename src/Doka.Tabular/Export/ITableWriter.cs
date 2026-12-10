namespace Doka.Tabular;

/// <summary>Writes the rows of one table into an output stream; implemented per format.</summary>
internal interface ITableWriter : IAsyncDisposable
{
    /// <summary>Gets the file row of the next data row, for error locations.</summary>
    long NextRowNumber { get; }

    /// <summary>Gets the file row where a field of the next data row starts behind the given preceding cells.</summary>
    long RowNumberOf(
        ReadOnlySpan<OutputCell> preceding
    );

    /// <summary>Writes the header row; called only when the call writes a header.</summary>
    Task WriteHeaderAsync(
        IReadOnlyList<ExportColumn> columns,
        CancellationToken cancellationToken
    );

    /// <summary>Writes one data row; throws <see cref="TabularResourceException" /> for format limits.</summary>
    Task WriteRowAsync(
        IReadOnlyList<OutputCell> cells,
        long recordNumber,
        CancellationToken cancellationToken
    );

    /// <summary>Finishes the table.</summary>
    Task CompleteTableAsync(
        CancellationToken cancellationToken
    );
}
