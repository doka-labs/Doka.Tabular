namespace Doka.Tabular;

/// <summary>
/// Creates import destinations whose rows the application writes itself, for typed maps and, with
/// <see cref="TabularRow" />, for row maps. The destination follows the strategy of the call like an EF Core target:
/// a strict import writes nothing when a record is invalid, a partial import writes the valid records.
/// </summary>
[PublicAPI]
public static class TabularBatchDestination
{
    /// <summary>
    /// Creates a destination that writes, completes, and abandons through <paramref name="writer" />.
    /// </summary>
    /// <typeparam name="T">The record type of the map.</typeparam>
    /// <param name="writer">The writer; one call uses it for all sheets that name it.</param>
    /// <param name="options">The batch size and the sheet setting.</param>
    /// <returns>The destination for an import call or a workbook sheet.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="writer" /> or <paramref name="options" /> is <see langword="null" />.</exception>
    public static TabularImportDestination<T> For<T>(
        ITabularBatchWriter<T> writer,
        TabularBatchOptions options
    )
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(options);

        return new BatchDestination<T, T>(writer, static row => row.Item, writer.WriteAsync, writer, options);
    }

    /// <summary>
    /// Creates a destination that passes each batch to <paramref name="write" />. A batch counts as imported once the
    /// function returns; there is no completion or abandonment, so a strict import that fails while writing keeps
    /// the batches written before, and a batch whose function fails or is canceled counts as uncertain.
    /// </summary>
    /// <typeparam name="T">The record type of the map.</typeparam>
    /// <param name="write">The function that stores one batch.</param>
    /// <param name="options">The batch size and the sheet setting.</param>
    /// <returns>The destination for an import call or a workbook sheet.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="write" /> or <paramref name="options" /> is <see langword="null" />.</exception>
    public static TabularImportDestination<T> For<T>(
        Func<IReadOnlyList<T>, CancellationToken, Task> write,
        TabularBatchOptions options
    )
    {
        ArgumentNullException.ThrowIfNull(write);
        ArgumentNullException.ThrowIfNull(options);

        var writer = new DelegateBatchWriter<T>(write);

        return new BatchDestination<T, T>(writer, static row => row.Item, writer.WriteAsync, null, options);
    }

    /// <summary>
    /// Creates a destination like <see cref="For{T}(ITabularBatchWriter{T}, TabularBatchOptions)" /> whose writer
    /// receives each record with the record number and the row it was read from.
    /// </summary>
    /// <typeparam name="T">The record type of the map.</typeparam>
    /// <param name="writer">The writer; one call uses it for all sheets that name it.</param>
    /// <param name="options">The batch size and the sheet setting.</param>
    /// <returns>The destination for an import call or a workbook sheet.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="writer" /> or <paramref name="options" /> is <see langword="null" />.</exception>
    public static TabularImportDestination<T> ForLocated<T>(
        ITabularBatchWriter<TabularItemLocation<T>> writer,
        TabularBatchOptions options
    )
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(options);

        return new BatchDestination<T, TabularItemLocation<T>>(
            writer,
            static row => row.Location,
            writer.WriteAsync,
            writer,
            options);
    }

    /// <summary>
    /// Creates a destination like <see cref="For{T}(Func{IReadOnlyList{T}, CancellationToken, Task}, TabularBatchOptions)" />
    /// whose function receives each record with the record number and the row it was read from.
    /// </summary>
    /// <typeparam name="T">The record type of the map.</typeparam>
    /// <param name="write">The function that stores one batch.</param>
    /// <param name="options">The batch size and the sheet setting.</param>
    /// <returns>The destination for an import call or a workbook sheet.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="write" /> or <paramref name="options" /> is <see langword="null" />.</exception>
    public static TabularImportDestination<T> ForLocated<T>(
        Func<IReadOnlyList<TabularItemLocation<T>>, CancellationToken, Task> write,
        TabularBatchOptions options
    )
    {
        ArgumentNullException.ThrowIfNull(write);
        ArgumentNullException.ThrowIfNull(options);

        var writer = new DelegateBatchWriter<TabularItemLocation<T>>(write);

        return new BatchDestination<T, TabularItemLocation<T>>(
            writer,
            static row => row.Location,
            writer.WriteAsync,
            null,
            options);
    }
}
