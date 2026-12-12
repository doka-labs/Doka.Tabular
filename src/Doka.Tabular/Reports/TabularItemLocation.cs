namespace Doka.Tabular;

/// <summary>
/// An item with the source coordinates of the record it was read from: in <see cref="ImportReport{T}.ItemLocations" />
/// and in the batches of a destination that <c>ForLocated</c> of <see cref="TabularBatchDestination" /> creates.
/// </summary>
/// <typeparam name="T">The record type of the report.</typeparam>
[PublicAPI]
public readonly struct TabularItemLocation<T>
{
    internal TabularItemLocation(
        T item,
        long recordNumber,
        long rowNumber
    )
    {
        Item = item;
        RecordNumber = recordNumber;
        RowNumber = rowNumber;
    }

    /// <summary>
    /// Gets the item; in a report the same instance as at the same position in <see cref="ImportReport{T}.Items" />.
    /// </summary>
    public T Item { get; }

    /// <summary>Gets the one-based logical record position, excluding the header.</summary>
    public long RecordNumber { get; }

    /// <summary>Gets the CSV line where the record starts or the worksheet row.</summary>
    public long RowNumber { get; }
}
