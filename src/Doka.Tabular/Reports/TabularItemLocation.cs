namespace Doka.Tabular;

/// <summary>
/// An item of <see cref="ImportReport{T}.Items" /> with the source coordinates of the record it was read from.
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

    /// <summary>Gets the item; the same instance as at the same position in <see cref="ImportReport{T}.Items" />.</summary>
    public T Item { get; }

    /// <summary>Gets the one-based logical record position, excluding the header.</summary>
    public long RecordNumber { get; }

    /// <summary>Gets the CSV line where the record starts or the worksheet row.</summary>
    public long RowNumber { get; }
}
